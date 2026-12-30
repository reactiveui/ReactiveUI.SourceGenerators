// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using ReactiveUI.Binding.SourceGenerators.Helpers;

namespace ReactiveUI.Binding.Analyzer.Analyzers;

/// <summary>Indexes the dispatch branches of one generated overload during a compilation's analysis.</summary>
/// <remarks>
/// The compiler has already supplied the caller arguments. Checking them against the generated conditions
/// avoids binding the selectors again and also covers members introduced by another generator.
/// </remarks>
internal sealed class GeneratedBindingDispatch
{
    /// <summary>The branches indexed by the first expression, property name or caller line.</summary>
    private readonly Dictionary<object, List<IfStatementSyntax>> _branches = [];

    /// <summary>The parameter that selects a bucket of candidate branches.</summary>
    private readonly string _parameter = string.Empty;

    /// <summary>Names used by each file-and-line worker, which has no caller-expression arguments to compare.</summary>
    private readonly Dictionary<string, HashSet<string>>? _legacyMembers;

    /// <summary>Initializes a new instance of the <see cref="GeneratedBindingDispatch"/> class.</summary>
    /// <param name="declaration">The syntax reference of a generated dispatch overload.</param>
    /// <param name="ct">Cancels reading the generated syntax.</param>
    internal GeneratedBindingDispatch(SyntaxReference declaration, CancellationToken ct)
    {
        var method = (MethodDeclarationSyntax)declaration.GetSyntax(ct);
        foreach (var statement in method.Body!.Statements)
        {
            for (var branch = statement as IfStatementSyntax; branch is not null; branch = branch.Else?.Statement as IfStatementSyntax)
            {
                ct.ThrowIfCancellationRequested();
                var condition = branch.Condition;
                while (condition is BinaryExpressionSyntax andExpression && andExpression.IsKind(SyntaxKind.LogicalAndExpression))
                {
                    condition = andExpression.Left;
                }

                var equality = (BinaryExpressionSyntax)condition;
                _parameter = ((IdentifierNameSyntax)equality.Left).Identifier.ValueText;
                var value = ((LiteralExpressionSyntax)equality.Right).Token.Value!;
                if (!_branches.TryGetValue(value, out var candidates))
                {
                    _branches.Add(value, candidates = []);
                }

                candidates.Add(branch);
            }
        }

        if (_parameter == "callerLineNumber")
        {
            _legacyMembers = WorkerMembers(method, ct);
        }
    }

    /// <summary>Checks whether the supplied caller data selects exactly one implementation.</summary>
    /// <param name="invocation">The bound call with its implicit caller arguments.</param>
    /// <param name="ambiguous">Whether different workers would accept this call.</param>
    /// <returns>Whether the call reaches any worker.</returns>
    internal bool Contains(IInvocationOperation invocation, out bool ambiguous)
    {
        ambiguous = false;
        if (Argument(invocation, _parameter) is not { } key || !_branches.TryGetValue(key, out var candidates))
        {
            return false;
        }

        IfStatementSyntax? match = null;
        foreach (var candidate in candidates)
        {
            if (!Matches(candidate.Condition, invocation))
            {
                continue;
            }

            if (_legacyMembers is null)
            {
                return true;
            }

            if (match is not null && !match.Statement.IsEquivalentTo(candidate.Statement))
            {
                ambiguous = true;
                return true;
            }

            match = candidate;
        }

        return match is not null && HasSelectorMembers(match, invocation, _legacyMembers!);
    }

    /// <summary>Indexes only the workers following this overload, stopping at the next public declaration.</summary>
    /// <param name="method">The generated overload.</param>
    /// <param name="ct">Cancels reading the generated syntax.</param>
    /// <returns>The members each worker reads or writes.</returns>
    private static Dictionary<string, HashSet<string>> WorkerMembers(MethodDeclarationSyntax method, CancellationToken ct)
    {
        var members = ((ClassDeclarationSyntax)method.Parent!).Members;
        var workers = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        for (var index = members.IndexOf(method) + 1; index < members.Count; index++)
        {
            ct.ThrowIfCancellationRequested();

            // ToProperty can cache event arguments in a field immediately before its worker.
            if (members[index] is not MethodDeclarationSyntax worker)
            {
                continue;
            }

            if (!worker.Modifiers.Any(SyntaxKind.PrivateKeyword))
            {
                break;
            }

            var names = new HashSet<string>(StringComparer.Ordinal);
            CollectNames(worker.Body!, names);
            workers[worker.Identifier.ValueText] = names;
        }

        return workers;
    }

    /// <summary>Reads generated access and notification names directly from syntax without binding the worker.</summary>
    /// <param name="node">A node in the implementation.</param>
    /// <param name="names">The names already encountered.</param>
    private static void CollectNames(SyntaxNode node, HashSet<string> names)
    {
        if (node is MemberAccessExpressionSyntax access)
        {
            _ = names.Add(access.Name.Identifier.ValueText);
        }
        else if (node is LiteralExpressionSyntax { Token.Value: string name })
        {
            _ = names.Add(name);
        }

        foreach (var child in node.ChildNodesAndTokens())
        {
            if (child.IsNode)
            {
                CollectNames(child.AsNode()!, names);
            }
        }
    }

    /// <summary>A selector invisible during generation can share its line with a supported selector.</summary>
    /// <param name="branch">The branch matching this file and line.</param>
    /// <param name="invocation">The consumer call.</param>
    /// <param name="workers">The members used by each implementation.</param>
    /// <returns>Whether the selected implementation can read all the named paths.</returns>
    private static bool HasSelectorMembers(IfStatementSyntax branch, IInvocationOperation invocation, Dictionary<string, HashSet<string>> workers)
    {
        var worker = ((BlockSyntax)branch.Statement).Statements[0];

        // ToProperty with an out parameter assigns the helper before returning it.
        var expression = worker is ReturnStatementSyntax statement
            ? statement.Expression!
            : ((AssignmentExpressionSyntax)((ExpressionStatementSyntax)worker).Expression).Right;
        var names = workers[((SimpleNameSyntax)((InvocationExpressionSyntax)expression).Expression).Identifier.ValueText];
        foreach (var argument in invocation.Arguments)
        {
            if (argument.Value.Syntax is not LambdaExpressionSyntax { Body: ExpressionSyntax body }
                || !ExtractorValidation.IsPropertySelectorName(argument.Parameter!.Name))
            {
                continue;
            }

            for (var link = PathSyntax.Link(body); PathSyntax.IsMember(link); link = PathSyntax.Link(PathSyntax.Receiver(link)))
            {
                if (!names.Contains(PathSyntax.Name(link).Identifier.ValueText))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Reads a constant expression, caller location or explicitly supplied property name.</summary>
    /// <param name="invocation">The call being checked.</param>
    /// <param name="parameter">The parameter tested by the generated branch.</param>
    /// <returns>The argument value when it is known at compile time.</returns>
    private static object? Argument(IInvocationOperation invocation, string parameter)
    {
        foreach (var argument in invocation.Arguments)
        {
            if (argument.Parameter!.Name == parameter && argument.Value.ConstantValue.Value is { } value)
            {
                return value;
            }
        }

        return null;
    }

    /// <summary>Evaluates the equality and path tests written by the dispatch emitters.</summary>
    /// <param name="condition">A generated branch condition.</param>
    /// <param name="invocation">The call the branch may handle.</param>
    /// <returns>Whether all required arguments select this branch.</returns>
    private static bool Matches(ExpressionSyntax condition, IInvocationOperation invocation) =>
        condition switch
        {
            ParenthesizedExpressionSyntax parens => Matches(parens.Expression, invocation),
            BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.LogicalAndExpression) =>
                Matches(binary.Left, invocation) && Matches(binary.Right, invocation),
            BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.LogicalOrExpression) =>
                Matches(binary.Left, invocation) || Matches(binary.Right, invocation),
            BinaryExpressionSyntax equality =>
                Equals(Argument(invocation, ((IdentifierNameSyntax)equality.Left).Identifier.ValueText), ((LiteralExpressionSyntax)equality.Right).Token.Value),
            _ => MatchesFile((InvocationExpressionSyntax)condition, invocation),
        };

    /// <summary>Checks the path suffix or exact relative file name used for legacy dispatch.</summary>
    /// <param name="test">The generated path comparison.</param>
    /// <param name="invocation">The call supplying the path.</param>
    /// <returns>Whether the compiler supplied a matching file name.</returns>
    private static bool MatchesFile(InvocationExpressionSyntax test, IInvocationOperation invocation)
    {
        if (Argument(invocation, "callerFilePath") is not string path)
        {
            return false;
        }

        var arguments = test.ArgumentList.Arguments;
        var suffix = ((LiteralExpressionSyntax)arguments[0].Expression).Token.ValueText;
        var comparison = ((MemberAccessExpressionSyntax)arguments[1].Expression).Name.Identifier.ValueText == "Ordinal"
            ? StringComparison.Ordinal
            : StringComparison.OrdinalIgnoreCase;
        return ((MemberAccessExpressionSyntax)test.Expression).Name.Identifier.ValueText == "Equals"
            ? path.Equals(suffix, comparison)
            : path.EndsWith(suffix, comparison);
    }
}
