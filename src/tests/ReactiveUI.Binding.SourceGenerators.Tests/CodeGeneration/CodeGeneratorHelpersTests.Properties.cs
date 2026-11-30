// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ReactiveUI.Binding.SourceGenerators.CodeGeneration;
using ReactiveUI.Binding.SourceGenerators.Tests.Helpers;
using CharSearchValues = System.Buffers.SearchValues<char>;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;
using SearchValues = System.Buffers.SearchValues;

namespace ReactiveUI.Binding.SourceGenerators.Tests.CodeGeneration;

/// <summary>Property-based tests for <see cref="CodeGeneratorHelpers"/>.</summary>
public partial class CodeGeneratorHelpersTests
{
    /// <summary>The most selector texts generated for one condition.</summary>
    private const int MaxSelectors = 4;

    /// <summary>The longest generated call-site path.</summary>
    private const int MaxPathLength = 10;

    /// <summary>The highest branch position a condition is written for.</summary>
    private const int MaxBranchIndex = 2;

    /// <summary>The number of ways a call-site path is built from its suffix.</summary>
    private const int PathVariants = 4;

    /// <summary>The path variant that is the suffix spelled as the generator wrote it.</summary>
    private const int SameSpelling = 0;

    /// <summary>The path variant that is the suffix with its slash flipped.</summary>
    private const int AlternateSpelling = 1;

    /// <summary>The path variant that holds extra text after the suffix.</summary>
    private const int TrailingText = 2;

    /// <summary>The path variant that is the suffix in upper case.</summary>
    private const int UpperSpelling = 3;

    /// <summary>The characters a regular string literal cannot hold raw.</summary>
    private static readonly CharSearchValues LiteralBreakers = SearchValues.Create("\\\"\n\r\t\0\u0085\u2028\u2029\u007F\u001B\v\f\a\b");

    /// <summary>Generates the last two segments of a path: letters, with separators, quotes and backslashes mixed in.</summary>
    private static readonly Gen<string> PathSuffixes =
        Gen.OneOf('a', 'B', 'c', '/', '/', '\\', '"', ' ', 'é', '.').Array[0, MaxPathLength]
            .Select(static characters => new string(characters));

    /// <summary>Generates the text in front of a path suffix.</summary>
    private static readonly Gen<string> PathPrefixes =
        Gen.OneOf('x', 'Y', '/', '\\', ':').Array[0, MaxPathLength]
            .Select(static characters => new string(characters));

    /// <summary>The escaped text is exactly what the writer writes, and text needing no escape comes back as the same instance.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_EscapeString_MatchesTheWriterAndKeepsCleanText() =>
        Utf16TextGenerators.AnyText.SampleAsync(static async text =>
        {
            var escaped = CodeGeneratorHelpers.EscapeString(text);

            await Assert.That(escaped).IsEqualTo(new SourceWriter().AppendEscaped(text).ToString());
            await Assert.That(((LiteralExpressionSyntax)SyntaxFactory.ParseExpression($"\"{escaped}\"")).Token.ValueText).IsEqualTo(text);
            if (text.AsSpan().IndexOfAny(LiteralBreakers) < 0)
            {
                await Assert.That(escaped).IsSameReferenceAs(text);
            }
        });

    /// <summary>Text with nothing to escape is returned as the same string instance.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_EscapeString_PlainText_ReturnsTheSameInstance() =>
        Utf16TextGenerators.PlainText.SampleAsync(static async text =>
            await Assert.That(CodeGeneratorHelpers.EscapeString(text)).IsSameReferenceAs(text));

    /// <summary>The test for one captured expression parameter parses as a comparison that holds the text a call site spelled.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_AppendExpressionTextTest_ParsesAsAComparisonWithTheText() =>
        Utf16TextGenerators.AnyText.SampleAsync(static async text =>
        {
            var condition = CodeGeneratorHelpers.AppendExpressionTextTest(new(), "expression", text).ToString();
            var expression = SyntaxFactory.ParseExpression(condition);

            await Assert.That(expression.GetDiagnostics().Any()).IsFalse();
            await Assert.That(expression.FullSpan.Length).IsEqualTo(condition.Length);
            await Assert.That(expression.IsKind(SyntaxKind.EqualsExpression)).IsTrue();
            await Assert.That(Literals(expression).Single()).IsEqualTo(text);
        });

    /// <summary>The branch that matches both selectors of a call site parses as an <c>if</c> over both texts, whatever they hold.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_AppendExpressionDispatchCondition_ParsesAsABranchOverBothTexts() =>
        Gen.Select(Utf16TextGenerators.AnyText, Utf16TextGenerators.AnyText, Gen.Int[0, MaxBranchIndex]).SampleAsync(static async (first, second, index) =>
        {
            var writer = new SourceWriter();
            CodeGeneratorHelpers.AppendExpressionDispatchCondition(writer, index, "a", first, "b", second);
            var statement = ParseBranch(writer, index);

            await Assert.That(statement.GetDiagnostics().Any()).IsFalse();
            await Assert.That(Literals(statement.Condition).ToArray()).IsEquivalentTo([first, second]);
            await Assert.That(statement.Condition.IsKind(SyntaxKind.LogicalAndExpression)).IsTrue();
        });

    /// <summary>The branch that matches each selector of a call site parses as an <c>if</c> over every text, whatever they hold.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_AppendSelectorTextCondition_ParsesAsABranchOverEveryText() =>
        Gen.Select(Utf16TextGenerators.AnyText.Array[1, MaxSelectors], Gen.Int[0, MaxBranchIndex]).SampleAsync(static async (texts, index) =>
        {
            var writer = new SourceWriter();
            CodeGeneratorHelpers.AppendSelectorTextCondition(writer, index, "selector", new(texts), texts.Length);
            var statement = ParseBranch(writer, index);

            await Assert.That(statement.GetDiagnostics().Any()).IsFalse();
            await Assert.That(Literals(statement.Condition).ToArray()).IsEquivalentTo(texts);
        });

    /// <summary>
    /// The path test parses for any suffix, and the call-site paths it accepts are exactly those that end with the suffix
    /// spelled with either separator at its one slash, whatever the case.
    /// </summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_AppendCallerFilePathTest_AcceptsEitherSeparatorIgnoringCase() =>
        Gen.Select(PathSuffixes, PathPrefixes, Gen.Int[0, PathVariants], Gen.Bool).SampleAsync(static async (suffix, prefix, variant, upper) =>
        {
            var condition = CodeGeneratorHelpers.AppendCallerFilePathTest(new(), suffix).ToString();
            var expression = SyntaxFactory.ParseExpression(condition);

            await Assert.That(expression.GetDiagnostics().Any()).IsFalse();
            await Assert.That(expression.FullSpan.Length).IsEqualTo(condition.Length);

            var slash = suffix.IndexOf('/');
            var alternate = slash < 0 ? suffix : $"{suffix[..slash]}\\{suffix[(slash + 1)..]}";
            var path = variant switch
            {
                SameSpelling => $"{prefix}{suffix}",
                AlternateSpelling => $"{prefix}{alternate}",
                TrailingText => $"{prefix}{suffix}!",
                UpperSpelling => $"{prefix}{suffix.ToUpperInvariant()}",
                _ => prefix,
            };
            if (upper)
            {
                path = path.ToUpperInvariant();
            }

            var expected = path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(alternate, StringComparison.OrdinalIgnoreCase);
            var actual = Literals(expression).Any(literal => path.EndsWith(literal, StringComparison.OrdinalIgnoreCase));

            await Assert.That(actual).IsEqualTo(expected);
        });

    /// <summary>Parses the branch a condition writer opened, closing its block, after an earlier branch when it is an <c>else if</c>.</summary>
    /// <param name="writer">The writer the condition was written to.</param>
    /// <param name="index">The branch's position.</param>
    /// <returns>The parsed <c>if</c> statement.</returns>
    private static IfStatementSyntax ParseBranch(SourceWriter writer, int index)
    {
        var branch = $"{writer}}}\n";
        var source = index == 0 ? branch : $"if (false)\n{{\n}}\n{branch}";
        var statement = (IfStatementSyntax)SyntaxFactory.ParseStatement(source);
        return index == 0 ? statement : (IfStatementSyntax)statement.Else!.Statement;
    }

    /// <summary>Reads the values of the string literals in an expression, in source order.</summary>
    /// <param name="node">The expression.</param>
    /// <returns>The literals' values.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IEnumerable<string> Literals(SyntaxNode node) =>
        node.DescendantNodesAndSelf().OfType<LiteralExpressionSyntax>()
            .Where(static literal => literal.IsKind(SyntaxKind.StringLiteralExpression))
            .Select(static literal => literal.Token.ValueText);
}
