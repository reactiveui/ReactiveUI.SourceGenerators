// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using CultureInfo = System.Globalization.CultureInfo;
using StringBuilder = System.Text.StringBuilder;

namespace ReactiveUI.Binding.SourceGenerators.Tests.CodeGeneration;

/// <summary>Property-based tests for <see cref="PooledStringBuilder"/>.</summary>
public partial class PooledStringBuilderTests
{
    /// <summary>The longest text generated for one append, long enough to outgrow even a doubled default buffer.</summary>
    private const int MaxTextLength = 1200;

    /// <summary>The most appends generated for one builder.</summary>
    private const int MaxOperations = 24;

    /// <summary>The most builders held at once, more than the per-thread free list keeps.</summary>
    private const int MaxLiveBuilders = 40;

    /// <summary>Generates text from the whole character range, including surrogates and controls.</summary>
    private static readonly Gen<string> Texts = Gen.Char.Array[0, MaxTextLength].Select(static characters => new string(characters));

    /// <summary>Generates one append: the kind of value, then the value of each kind.</summary>
    private static readonly Gen<(AppendKind Kind, string Text, char Character, bool Flag, int Number)> Operations =
        Gen.Select(Gen.Enum<AppendKind>(), Texts, Gen.Char, Gen.Bool, Gen.Int);

    /// <summary>The kinds of value a builder can be appended to.</summary>
    private enum AppendKind
    {
        /// <summary>A string.</summary>
        Text = 0,

        /// <summary>A character.</summary>
        Character = 1,

        /// <summary>A boolean.</summary>
        Flag = 2,

        /// <summary>An integer.</summary>
        Number = 3,

        /// <summary>A null string.</summary>
        Nothing = 4,
    }

    /// <summary>Any sequence of appends renders the same text as the framework builder, and ToString leaves the builder usable.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Property_Appends_MatchTheFrameworkBuilder()
    {
        var generator = Operations.Array[0, MaxOperations];

        await generator.SampleAsync(static async operations =>
        {
            var builder = new PooledStringBuilder();
            var model = new StringBuilder();

            foreach (var (kind, text, character, flag, number) in operations)
            {
                Append(builder, model, kind, text, character, flag, number);

                await Assert.That(builder.Length).IsEqualTo(model.Length);
            }

            await Assert.That(builder.ToString()).IsEqualTo(model.ToString());
            await Assert.That(builder.ToString()).IsEqualTo(model.ToString());
            await Assert.That(builder.ToStringAndReturn()).IsEqualTo(model.ToString());
        });
    }

    /// <summary>An integer renders as its invariant decimal text, at every position in the buffer.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Property_IntegerAppend_MatchesInvariantFormatting()
    {
        foreach (var edge in new[] { int.MinValue, -1, 0, 1, int.MaxValue })
        {
            await Assert.That(new PooledStringBuilder().Append(edge).ToStringAndReturn())
                .IsEqualTo(edge.ToString(CultureInfo.InvariantCulture));
        }

        var generator = Gen.Select(Texts, Gen.Int, Gen.Int[0, MaxTextLength]);

        await generator.SampleAsync(static async (prefix, number, capacity) =>
        {
            var builder = new PooledStringBuilder(capacity);
            _ = builder.Append(prefix).Append(number);

            await Assert.That(builder.ToStringAndReturn())
                .IsEqualTo(prefix + number.ToString(CultureInfo.InvariantCulture));
        });
    }

    /// <summary>A cleared builder holds nothing of what it held before, however its buffer was reused.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Property_ClearedBuilder_KeepsNoEarlierContent()
    {
        var generator = Gen.Select(Texts, Texts);

        await generator.SampleAsync(static async (first, second) =>
        {
            var builder = new PooledStringBuilder();
            _ = builder.Append(first).Clear();

            await Assert.That(builder.Length).IsEqualTo(0);
            await Assert.That(builder.ToString()).IsEqualTo(string.Empty);

            await Assert.That(builder.Append(second).ToStringAndReturn()).IsEqualTo(second);
        });
    }

    /// <summary>Builders held at once never share content, and a builder rented after they return starts empty.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Property_LiveBuilders_NeverShareContent()
    {
        var generator = Texts.Array[0, MaxLiveBuilders];

        await generator.SampleAsync(static async fragments =>
        {
            var builders = new PooledStringBuilder[fragments.Length];
            for (var i = 0; i < fragments.Length; i++)
            {
                builders[i] = new PooledStringBuilder().Append(fragments[i]);
            }

            for (var i = 0; i < fragments.Length; i++)
            {
                await Assert.That(builders[i].ToString()).IsEqualTo(fragments[i]);
            }

            for (var i = 0; i < fragments.Length; i++)
            {
                builders[i].Return();
            }

            await Assert.That(new PooledStringBuilder().Length).IsEqualTo(0);
        });
    }

    /// <summary>Appends one value to the builder under test and to the framework builder it is compared with.</summary>
    /// <param name="builder">The builder under test.</param>
    /// <param name="model">The framework builder.</param>
    /// <param name="kind">The kind of value to append.</param>
    /// <param name="text">The string to append for a string.</param>
    /// <param name="character">The character to append for a character.</param>
    /// <param name="flag">The boolean to append for a boolean.</param>
    /// <param name="number">The integer to append for an integer.</param>
    private static void Append(PooledStringBuilder builder, StringBuilder model, AppendKind kind, string text, char character, bool flag, int number)
    {
        switch (kind)
        {
            case AppendKind.Text:
            {
                _ = builder.Append(text);
                _ = model.Append(text);
                break;
            }

            case AppendKind.Character:
            {
                _ = builder.Append(character);
                _ = model.Append(character);
                break;
            }

            case AppendKind.Flag:
            {
                _ = builder.Append(flag);
                _ = model.Append(flag);
                break;
            }

            case AppendKind.Number:
            {
                _ = builder.Append(number);
                _ = model.Append(number.ToString(CultureInfo.InvariantCulture));
                break;
            }

            default:
            {
                _ = builder.Append((string?)null);
                break;
            }
        }
    }
}
