// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.SourceGenerators.CodeGeneration;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Checks isolation between live builders and reset between rents.</summary>
public sealed class PooledBuilderTests
{
    /// <summary>More live builders than the pool can retain.</summary>
    private const int LiveBuilderCount = 10;

    /// <summary>The largest ordinary requested capacity.</summary>
    private const int SmallCapacity = 64;

    /// <summary>A capacity too large to be worth retaining.</summary>
    private const int OversizedCapacity = 300_000;

    /// <summary>The maximum text length for each builder.</summary>
    private const int MaxTextLength = 48;

    /// <summary>Checks that content is isolated and every reused builder is empty at rent time.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task RentAndReturn_OverlappingLifetimes_KeepTextIndependent() =>
        Gen.Select(Gen.Int[0, SmallCapacity], Gen.Char.Array[0, MaxTextLength].Select(static chars => new string(chars)))
            .Array[LiveBuilderCount].SampleAsync(static async samples =>
            {
                var builders = samples.Select(static sample => PooledBuilder.Rent(sample.Item1)).ToArray();
                var initiallyEmpty = Array.TrueForAll(builders, static builder => builder.Length == 0);
                for (var index = 0; index < builders.Length; index++)
                {
                    _ = builders[index].Append(samples[index].Item2);
                }

                var text = builders.Select(PooledBuilder.ToStringAndReturn).ToArray();
                var oversized = PooledBuilder.Rent(OversizedCapacity);
                var oversizedStartsEmpty = oversized.Length == 0;
                PooledBuilder.Return(oversized);
                var reused = PooledBuilder.Rent(0);
                var reusedStartsEmpty = reused.Length == 0;
                PooledBuilder.Return(reused);

                await Assert.That(initiallyEmpty && oversizedStartsEmpty && reusedStartsEmpty).IsTrue();
                await Assert.That(text.SequenceEqual(samples.Select(static sample => sample.Item2))).IsTrue();
            });
}
