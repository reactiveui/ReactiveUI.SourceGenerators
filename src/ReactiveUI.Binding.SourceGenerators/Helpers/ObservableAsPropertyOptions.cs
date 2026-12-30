// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ReactiveUI.Binding.SourceGenerators.Helpers;

/// <summary>The named arguments of an <c>[ObservableAsProperty]</c> that change what the generator writes.</summary>
/// <param name="ReadOnly">Whether the helper field is <c>readonly</c>.</param>
/// <param name="UseProtected">Whether the helper field is <c>protected</c> rather than <c>private</c>.</param>
/// <param name="InitialValue">The value the property returns until its helper is assigned, or null.</param>
/// <param name="InitialValueMember">An optional static member supplying the initial value.</param>
internal readonly record struct ObservableAsPropertyOptions(bool ReadOnly, bool UseProtected, string? InitialValue, string? InitialValueMember)
{
    /// <summary>The argument that supplies an expression or literal.</summary>
    internal const string ValueArgument = nameof(InitialValue);

    /// <summary>The argument that names a static member.</summary>
    internal const string MemberArgument = nameof(InitialValueMember);

    /// <summary>Reads the options from an attribute, ignoring any argument of an unexpected type.</summary>
    /// <param name="attribute">The <c>[ObservableAsProperty]</c> attribute.</param>
    /// <returns>The options; the defaults for any argument not given.</returns>
    internal static ObservableAsPropertyOptions Read(AttributeData attribute)
    {
        var readOnly = false;
        var useProtected = false;
        string? initialValue = null;
        string? member = null;
        var arguments = attribute.NamedArguments;
        for (var i = 0; i < arguments.Length; i++)
        {
            var (name, value) = (arguments[i].Key, arguments[i].Value.Value);
            switch (name)
            {
                case "ReadOnly" when value is bool flag:
                {
                    readOnly = flag;
                    break;
                }

                case "UseProtected" when value is bool flag:
                {
                    useProtected = flag;
                    break;
                }

                case ValueArgument when value is string text:
                {
                    initialValue = text;
                    break;
                }

                case MemberArgument when value is string text:
                {
                    member = text;
                    break;
                }
            }
        }

        return new(readOnly, useProtected, initialValue, member);
    }

    /// <summary>Checks the expression as an initializer in the property declaration's scope.</summary>
    /// <param name="property">The observable-backed property.</param>
    /// <param name="model">The semantic model for the declaring file, including its aliases.</param>
    /// <param name="position">The position where the property was declared.</param>
    /// <param name="ct">Cancels parsing and checking the initializer.</param>
    /// <param name="value">The expression to emit, or the unquoted value of a string literal.</param>
    /// <returns>Whether the initializer is valid or no initializer was specified.</returns>
    internal bool TryResolve(IPropertySymbol property, SemanticModel model, int position, CancellationToken ct, out string? value)
    {
        if (InitialValueMember is { } member)
        {
            value = InitialValue is null ? StaticMember(property, model, position, member) : null;
            return value is not null;
        }

        value = InitialValue;
        if (value is null || property.Type.SpecialType == SpecialType.System_String)
        {
            return true;
        }

        ct.ThrowIfCancellationRequested();
        var expression = SyntaxFactory.ParseExpression(value, options: model.SyntaxTree.Options);
        if (expression.Span.Length != value.Length)
        {
            value = expression.ToString();
        }

        return !expression.ContainsDiagnostics && !expression.ContainsDirectives
            && HasImplicitConversion(model, position, expression, property.Type, ct);
    }

    /// <summary>Checks the entire expression in the context of its destination type.</summary>
    /// <param name="model">The declaring semantic model.</param>
    /// <param name="position">The lookup position.</param>
    /// <param name="expression">The parsed expression.</param>
    /// <param name="destination">The property type.</param>
    /// <param name="ct">Cancels checking the initializer.</param>
    /// <returns>Whether the property type accepts the expression.</returns>
    private static bool HasImplicitConversion(SemanticModel model, int position, ExpressionSyntax expression, ITypeSymbol destination, CancellationToken ct)
    {
        if (expression is LiteralExpressionSyntax)
        {
            return model.ClassifyConversion(position, expression, destination).IsImplicit;
        }

        // A detached nameof needs a local binder. Checking the return of a static lambda also binds
        // target-typed expressions and rejects errors inside an otherwise convertible expression.
        var factory = SyntaxFactory.ParenthesizedLambdaExpression(expression).AddModifiers(SyntaxFactory.Token(SyntaxKind.StaticKeyword));
        return model.Compilation.GetTypeByMetadataName("System.Func`1") is { } func
            && model.ClassifyConversion(position, factory, func.Construct(destination)).IsImplicit
            && CanInitializeField(model, position, expression, ct);
    }

    /// <summary>Resolves a named initializer without permitting arbitrary code in the member name.</summary>
    /// <param name="property">The destination property.</param>
    /// <param name="model">The declaring semantic model.</param>
    /// <param name="position">The lookup position.</param>
    /// <param name="name">The unqualified member name.</param>
    /// <returns>The single accessible static member expression, or null.</returns>
    private static string? StaticMember(IPropertySymbol property, SemanticModel model, int position, string name)
    {
        if (!SyntaxFacts.IsValidIdentifier(name))
        {
            return null;
        }

        foreach (var member in model.LookupSymbols(position, property.ContainingType, name))
        {
            if (!member.IsStatic || !CanAssignMember(member, property, model, position))
            {
                continue;
            }

            var identifier = SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None ? name : $"@{name}";
            return member is IMethodSymbol ? $"{identifier}()" : identifier;
        }

        return null;
    }

    /// <summary>Checks the conversion of the selected value, including the range of an integral constant.</summary>
    /// <param name="member">A static member with the requested name.</param>
    /// <param name="property">The destination property.</param>
    /// <param name="model">The declaring semantic model.</param>
    /// <param name="position">The lookup position.</param>
    /// <returns>Whether the generated field can read and store this value.</returns>
    private static bool CanAssignMember(ISymbol member, IPropertySymbol property, SemanticModel model, int position)
    {
        if (member is IFieldSymbol { IsConst: true })
        {
            // Classifying only the type loses constant conversions such as const int to byte.
            return model.ClassifyConversion(position, SyntaxFactory.IdentifierName(member.Name), property.Type).IsImplicit;
        }

        var type = member switch
        {
            IFieldSymbol field => field.Type,
            IPropertySymbol { GetMethod: { } getter } source when model.Compilation.IsSymbolAccessibleWithin(getter, property.ContainingType) => source.Type,
            IMethodSymbol { Arity: 0, Parameters.IsEmpty: true, MethodKind: MethodKind.Ordinary } method => method.ReturnType,
            _ => null,
        };
        return type is not null && model.Compilation.ClassifyCommonConversion(type, property.Type).IsImplicit;
    }

    /// <summary>Checks for instance calls, which Roslyn can resolve even in a detached static lambda.</summary>
    /// <param name="model">The declaring semantic model.</param>
    /// <param name="position">The lookup position.</param>
    /// <param name="expression">The parsed initial value.</param>
    /// <param name="ct">Cancels the syntax walk.</param>
    /// <returns>Whether the expression can be evaluated before the constructor runs.</returns>
    private static bool CanInitializeField(SemanticModel model, int position, ExpressionSyntax expression, CancellationToken ct)
    {
        foreach (var node in expression.DescendantNodesAndSelf(static node =>
            node is not InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.Text: "nameof" } }))
        {
            if (node is ThisExpressionSyntax or BaseExpressionSyntax)
            {
                return false;
            }

            if (node is not InvocationExpressionSyntax { Expression: SimpleNameSyntax { Identifier.Text: not "nameof" } } call)
            {
                continue;
            }

            ct.ThrowIfCancellationRequested();
            var target = model.GetSpeculativeSymbolInfo(position, call, SpeculativeBindingOption.BindAsExpression);
            if (target.Symbol is IMethodSymbol { MethodKind: MethodKind.Ordinary, IsStatic: false })
            {
                return false;
            }
        }

        return true;
    }
}
