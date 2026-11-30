// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Binding.Helpers;
using TUnit.Assertions.Enums;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;

namespace ReactiveUI.Binding.Tests.Interactions;

/// <summary>Model checks for adding and removing registrations in a copy-on-write array.</summary>
public class CopyOnWriteArrayTests
{
    /// <summary>The largest item ID, in a small range that produces duplicates.</summary>
    private const int MaxItem = 3;

    /// <summary>The longest generated script.</summary>
    private const int MaxOperations = 24;

    /// <summary>Every addition or first-occurrence removal matches a list, while old views retain their contents and misses keep the same array.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_AddAndRemove_PreserveEveryPublishedSnapshot() =>
        Gen.Select(Gen.Bool, Gen.Int[0, MaxItem]).Array[1, MaxOperations].SampleAsync(static async operations =>
        {
            int[] actual = [];
            var model = new List<int>();
            var snapshots = new List<(int[] Published, int[] Expected)>();
            foreach (var (add, item) in operations)
            {
                snapshots.Add((actual, [.. model]));
                var prior = actual;
                if (add)
                {
                    CopyOnWriteArray.Add(ref actual, item);
                    model.Add(item);
                }
                else
                {
                    CopyOnWriteArray.Remove(ref actual, item);
                    if (!model.Remove(item))
                    {
                        await Assert.That(actual).IsSameReferenceAs(prior);
                    }
                }

                await Assert.That(actual).IsEquivalentTo(model, CollectionOrdering.Matching);
            }

            foreach (var (published, expected) in snapshots)
            {
                await Assert.That(published).IsEquivalentTo(expected, CollectionOrdering.Matching);
            }
        });
}
