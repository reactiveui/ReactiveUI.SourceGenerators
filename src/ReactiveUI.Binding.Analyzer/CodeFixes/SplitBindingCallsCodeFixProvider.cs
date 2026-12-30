// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Text;
using ReactiveUI.Binding.SourceGenerators;

namespace ReactiveUI.Binding.Analyzer.CodeFixes;

/// <summary>Separates adjacent binding statements that use the same caller line (RXUIBIND023).</summary>
[ExportCodeFixProvider(LanguageNames.CSharp)]
public sealed class SplitBindingCallsCodeFixProvider : CodeFixProvider
{
    /// <summary>The action offered for a line shared by distinct binding statements.</summary>
    private const string Title = "Move binding calls onto separate lines";

    /// <inheritdoc/>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } =
        new[] { DiagnosticWarnings.AmbiguousCallerLocation.Id }.ToImmutableArray();

    /// <inheritdoc/>
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <inheritdoc/>
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var document = context.Document;
        var root = await document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        var call = (InvocationExpressionSyntax)root!.FindNode(context.Span, getInnermostNodeForTie: true);
        if (call.FirstAncestorOrSelf<StatementSyntax>() is not { Parent: BlockSyntax block } statement)
        {
            return;
        }

        var text = await document.GetTextAsync(context.CancellationToken).ConfigureAwait(false);
        var line = text.Lines.GetLineFromPosition(statement.SpanStart);
        var changes = SplitStatements(block, line, text, call.Expression.GetLastToken().ValueText);
        if (changes.Count == 0)
        {
            return;
        }

        context.RegisterCodeFix(
            CodeAction.Create(Title, _ => Task.FromResult(document.WithText(text.WithChanges(changes))), Title),
            context.Diagnostics);
    }

    /// <summary>Replaces only the whitespace before each subsequent statement, preserving expressions and comments.</summary>
    /// <param name="block">The containing block.</param>
    /// <param name="line">The physical line containing the conflicting calls.</param>
    /// <param name="text">The document text.</param>
    /// <param name="name">The name of the ambiguous overload.</param>
    /// <returns>Whitespace edits, or none when the calls share a single expression.</returns>
    private static List<TextChange> SplitStatements(BlockSyntax block, TextLine line, SourceText text, string name)
    {
        var changes = new List<TextChange>();
        var indentEnd = line.Start;
        while (char.IsWhiteSpace(text[indentEnd]))
        {
            indentEnd++;
        }

        var indent = text.ToString(TextSpan.FromBounds(line.Start, indentEnd));
        var newline = line.End == line.EndIncludingLineBreak ? "\n" : text.ToString(TextSpan.FromBounds(line.End, line.EndIncludingLineBreak));
        var first = true;
        foreach (var statement in block.Statements)
        {
            if (!line.Span.Contains(statement.SpanStart) || !CallsMethod(statement, name))
            {
                continue;
            }

            if (first)
            {
                first = false;
                continue;
            }

            var start = statement.SpanStart;
            while (char.IsWhiteSpace(text[start - 1]))
            {
                start--;
            }

            changes.Add(new(TextSpan.FromBounds(start, statement.SpanStart), $"{newline}{indent}"));
        }

        return changes;
    }

    /// <summary>Leaves unrelated statements on the same line alone.</summary>
    /// <param name="statement">The statement to inspect.</param>
    /// <param name="name">The ambiguous method name.</param>
    /// <returns>Whether the statement contains a call to this method.</returns>
    private static bool CallsMethod(StatementSyntax statement, string name)
    {
        foreach (var node in statement.DescendantNodes())
        {
            if (node is InvocationExpressionSyntax call && call.Expression.GetLastToken().ValueText == name)
            {
                return true;
            }
        }

        return false;
    }
}
