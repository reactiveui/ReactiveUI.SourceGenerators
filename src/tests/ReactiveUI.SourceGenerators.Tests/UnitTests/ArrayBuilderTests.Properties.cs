// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.SourceGenerators.Helpers;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Checks pooled array construction against a list.</summary>
public sealed partial class ArrayBuilderTests
{
    /// <summary>The maximum number of writes to a builder during a sample.</summary>
    private const int MaxWrites = 12;

    /// <summary>The maximum number of items in a range.</summary>
    private const int MaxRange = 100;

    /// <summary>Checks all returned sequences, the count, and the next rent after a mixture of writes.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task AddAndAddRange_VariedSizes_MatchListModel() =>
        Gen.Select(Gen.Int, Gen.Int.Array[0, MaxRange], Gen.Bool).Array[1, MaxWrites].SampleAsync(static async writes =>
        {
            List<int> expected = [];
            List<int> enumerated = [];
            int[] copied;
            int[] span;
            int[] immutable;
            int count;

            using (var builder = ArrayBuilder<int>.Rent())
            {
                foreach (var (value, range, addSingle) in writes)
                {
                    if (addSingle)
                    {
                        builder.Add(value);
                        expected.Add(value);
                    }
                    else
                    {
                        builder.AddRange(range);
                        expected.AddRange(range);
                    }
                }

                foreach (var item in builder.AsEnumerable())
                {
                    enumerated.Add(item);
                }

                copied = builder.ToArray();
                span = builder.WrittenSpan.ToArray();
                immutable = builder.ToEquatableArray().AsSpan().ToArray();
                count = builder.Count;
            }

            int nextCount;
            using (var next = ArrayBuilder<int>.Rent())
            {
                nextCount = next.WrittenSpan.Length;
            }

            await Assert.That(count).IsEqualTo(expected.Count);
            await Assert.That(nextCount).IsEqualTo(0);
            await Assert.That(copied.SequenceEqual(expected)).IsTrue();
            await Assert.That(span.SequenceEqual(expected)).IsTrue();
            await Assert.That(immutable.SequenceEqual(expected)).IsTrue();
            await Assert.That(enumerated.SequenceEqual(expected)).IsTrue();
        });
}
