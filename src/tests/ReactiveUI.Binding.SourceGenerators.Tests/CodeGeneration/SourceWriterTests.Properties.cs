// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ReactiveUI.Binding.SourceGenerators.Tests.Helpers;
using CharSearchValues = System.Buffers.SearchValues<char>;
using CultureInfo = System.Globalization.CultureInfo;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;
using SearchValues = System.Buffers.SearchValues;
using StringBuilder = System.Text.StringBuilder;

namespace ReactiveUI.Binding.SourceGenerators.Tests.CodeGeneration;

/// <summary>Property-based tests for <see cref="SourceWriter"/>.</summary>
public partial class SourceWriterTests
{
    /// <summary>The most operations generated for one writer.</summary>
    private const int MaxOperations = 40;

    /// <summary>The deepest level the generated operations reach, past the writer's table of cached indents.</summary>
    private const int MaxLevel = 20;

    /// <summary>The most writers held at once, more than the per-thread free list keeps.</summary>
    private const int MaxLiveWriters = 20;

    /// <summary>The most words generated for one block.</summary>
    private const int MaxWords = 6;

    /// <summary>The longest generated word.</summary>
    private const int MaxWordLength = 8;

    /// <summary>The longest generated literal.</summary>
    private const int MaxLiteralLength = 12;

    /// <summary>Generates short text that contains no line break.</summary>
    private static readonly Gen<string> Words =
        Gen.Char['a', 'f'].Array[0, MaxWordLength].Select(static characters => new string(characters));

    /// <summary>Generates text that includes quotes and backslashes.</summary>
    private static readonly Gen<string> Literals =
        Gen.OneOf('a', 'b', '"', '\\', ' ').Array[0, MaxLiteralLength].Select(static characters => new string(characters));

    /// <summary>The characters a C# compiler ends a line at.</summary>
    private static readonly CharSearchValues RawLineBreaks = SearchValues.Create("\n\r\u0085\u2028\u2029");

    /// <summary>Generates the line ending used inside a block.</summary>
    private static readonly Gen<string> LineEndings = Gen.OneOf("\n", "\r\n");

    /// <summary>Generates one operation: its kind, then the text it may use and the line ending a block uses.</summary>
    private static readonly Gen<(LayoutStep Step, string First, string Second, string Literal, string Ending)> Operations =
        Gen.Select(Gen.Enum<LayoutStep>(), Words, Words, Literals, LineEndings);

    /// <summary>The operations a generated sequence is made of.</summary>
    private enum LayoutStep
    {
        /// <summary>Writes a line of text.</summary>
        Line = 0,

        /// <summary>Writes a blank line.</summary>
        BlankLine = 1,

        /// <summary>Moves one level deeper.</summary>
        Indent = 2,

        /// <summary>Moves one level shallower.</summary>
        Outdent = 3,

        /// <summary>Opens a brace block.</summary>
        OpenBlock = 4,

        /// <summary>Closes a brace block.</summary>
        CloseBlock = 5,

        /// <summary>Writes a block of two lines.</summary>
        Lines = 6,

        /// <summary>Writes a quoted and escaped literal.</summary>
        QuotedLiteral = 7,
    }

    /// <summary>Whatever a writer is asked to write, the text matches an independent model of the layout rules.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Property_Layout_MatchesTheModel()
    {
        var generator = Operations.Array[0, MaxOperations];

        await generator.SampleAsync(static async operations =>
        {
            var writer = SourceWriter.Rent();
            var model = new StringBuilder();
            var level = 0;

            foreach (var operation in operations)
            {
                level = Apply(writer, model, level, operation);

                await Assert.That(writer.Level).IsEqualTo(level);
                await Assert.That(writer.Length).IsEqualTo(model.Length);
            }

            await Assert.That(writer.ToString()).IsEqualTo(model.ToString());
            await Assert.That(writer.ToStringAndReturn()).IsEqualTo(model.ToString());
        });
    }

    /// <summary>A writer that has moved back out to the outermost level refuses to move out of it.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Property_Outdent_AtLevelZero_Throws()
    {
        var generator = Gen.Select(Words, Gen.Int[0, MaxLevel]);

        await generator.SampleAsync(static async (text, depth) =>
        {
            var writer = new SourceWriter();
            for (var i = 0; i < depth; i++)
            {
                _ = writer.Indent();
            }

            for (var i = 0; i < depth; i++)
            {
                _ = writer.Outdent();
            }

            _ = writer.Line(text);

            await Assert.That(() => writer.Outdent()).Throws<InvalidOperationException>();
            await Assert.That(writer.Level).IsEqualTo(0);
        });
    }

    /// <summary>Block text that ends without a line break still ends its last line, and no line carries trailing whitespace.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Property_Lines_EndEveryLineAndLeaveNoTrailingWhitespace()
    {
        var generator = Gen.Select(Words.Array[0, MaxWords], LineEndings, Gen.Int[0, MaxLevel]);

        await generator.SampleAsync(static async (words, ending, level) =>
        {
            var writer = new SourceWriter();
            for (var i = 0; i < level; i++)
            {
                _ = writer.Indent();
            }

            _ = writer.Lines(string.Join(ending, words));
            var text = writer.ToString();

            await Assert.That(text.Length == 0 || text[^1] == '\n').IsTrue();
            foreach (var line in text.Split('\n'))
            {
                await Assert.That(line.Length == 0 || line[^1] != ' ').IsTrue();
                await Assert.That(line.Contains('\r')).IsFalse();
            }
        });
    }

    /// <summary>A reset writer is empty at level zero and writes the same text as a fresh one.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Property_Reset_WritesLikeAFreshWriter()
    {
        var generator = Gen.Select(Words, Words, Gen.Int[0, MaxLevel]);

        await generator.SampleAsync(static async (earlier, later, level) =>
        {
            var reused = new SourceWriter();
            var fresh = new SourceWriter();
            for (var i = 0; i < level; i++)
            {
                _ = reused.Indent();
            }

            _ = reused.Line(earlier).Reset();

            await Assert.That(reused.Length).IsEqualTo(0);
            await Assert.That(reused.Level).IsEqualTo(0);
            await Assert.That(reused.Line(later).ToString()).IsEqualTo(fresh.Line(later).ToString());
        });
    }

    /// <summary>Writers held at once never share content, and a writer rented after they return starts empty.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Property_LiveWriters_NeverShareContent()
    {
        var generator = Gen.Select(Words.Array[0, MaxLiveWriters], Gen.Bool);

        await generator.SampleAsync(static async (lines, materialize) =>
        {
            var writers = new SourceWriter[lines.Length];
            for (var i = 0; i < lines.Length; i++)
            {
                writers[i] = SourceWriter.Rent().Line(lines[i]);
            }

            for (var i = 0; i < lines.Length; i++)
            {
                var expected = $"{lines[i]}\n";
                await Assert.That(writers[i].ToString()).IsEqualTo(expected);
                if (materialize)
                {
                    await Assert.That(writers[i].ToStringAndReturn()).IsEqualTo(expected);
                }
                else
                {
                    writers[i].Return();
                }
            }

            var next = SourceWriter.Rent();
            await Assert.That(next.Length).IsEqualTo(0);
            next.Return();
        });
    }

    /// <summary>Whatever text is quoted, the literal parses as one string literal with no diagnostics that reads back as the same text.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_AppendQuoted_ParsesBackToTheSameText() =>
        Utf16TextGenerators.AnyText.SampleAsync(static async text =>
        {
            var literal = new SourceWriter().AppendQuoted(text).ToString();
            var expression = SyntaxFactory.ParseExpression(literal);

            await Assert.That(expression.GetDiagnostics().Any()).IsFalse();
            await Assert.That(expression.IsKind(SyntaxKind.StringLiteralExpression)).IsTrue();
            await Assert.That(expression.FullSpan.Length).IsEqualTo(literal.Length);
            await Assert.That(((LiteralExpressionSyntax)expression).Token.ValueText).IsEqualTo(text);
        });

    /// <summary>The escaped text holds no raw line break, so a literal built from it stays on one line.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_AppendEscaped_LeavesNoRawLineBreak() =>
        Utf16TextGenerators.AnyText.SampleAsync(static async text =>
        {
            var escaped = new SourceWriter().AppendEscaped(text).ToString();

            await Assert.That(escaped.AsSpan().IndexOfAny(RawLineBreaks)).IsEqualTo(-1);
        });

    /// <summary>Applies one operation to the writer and to the model of what it must write.</summary>
    /// <param name="writer">The writer under test.</param>
    /// <param name="model">The model of the expected text.</param>
    /// <param name="level">The indentation level before the operation.</param>
    /// <param name="operation">The operation, with the text it may use and the line ending a block uses.</param>
    /// <returns>The indentation level after the operation.</returns>
    private static int Apply(SourceWriter writer, StringBuilder model, int level, (LayoutStep Step, string First, string Second, string Literal, string Ending) operation)
    {
        var (step, first, second, literal, ending) = operation;
        switch (step)
        {
            case LayoutStep.Line:
            {
                _ = writer.Line(first);
                WriteModelLine(model, level, first);
                return level;
            }

            case LayoutStep.BlankLine:
            {
                _ = writer.BlankLine();
                _ = model.Append('\n');
                return level;
            }

            case LayoutStep.Indent when level < MaxLevel:
            {
                _ = writer.Indent();
                return level + 1;
            }

            case LayoutStep.Outdent when level > 0:
            {
                _ = writer.Outdent();
                return level - 1;
            }

            case LayoutStep.OpenBlock when level < MaxLevel:
            {
                _ = writer.OpenBlock();
                WriteModelLine(model, level, "{");
                return level + 1;
            }

            case LayoutStep.CloseBlock when level > 0:
            {
                _ = writer.CloseBlock();
                WriteModelLine(model, level - 1, "}");
                return level - 1;
            }

            case LayoutStep.Lines:
            {
                _ = writer.Lines($"{first}{ending}{second}{ending}");
                WriteModelLine(model, level, first);
                WriteModelLine(model, level, second);
                return level;
            }

            case LayoutStep.QuotedLiteral:
            {
                _ = writer.Append("value = ").AppendQuoted(literal).Append(';').EndLine();
                var escaped = literal.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);
                WriteModelLine(model, level, string.Create(CultureInfo.InvariantCulture, $"value = \"{escaped}\";"));
                return level;
            }

            default:
            {
                return level;
            }
        }
    }

    /// <summary>Appends one line to the model: its indentation when it has text, then the text and a line break.</summary>
    /// <param name="model">The model builder.</param>
    /// <param name="level">The indentation level the line is written at.</param>
    /// <param name="text">The text of the line.</param>
    private static void WriteModelLine(StringBuilder model, int level, string text)
    {
        if (text.Length > 0)
        {
            _ = model.Append(' ', level * SourceWriter.IndentWidth).Append(text);
        }

        _ = model.Append('\n');
    }
}
