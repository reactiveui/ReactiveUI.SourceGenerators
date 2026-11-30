// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Binding.Tests.TestModels;

namespace ReactiveUI.Binding.Tests.Bindings;

/// <summary>Checks ordered property callbacks against a distinct-value model.</summary>
public sealed partial class ObservableAsPropertyHelperTests
{
    /// <summary>Deferred and scheduled helpers keep the seed until activation and report each distinct update in order.</summary>
    /// <param name="scheduled">Whether writes wait for a manual sequencer.</param>
    /// <param name="deferred">Whether the first value read activates the source.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MatrixDataSource]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task Value_WithBursts_MatchesDistinctValuesAndCallbackOrder(
        [Matrix(false, true)] bool scheduled,
        [Matrix(false, true)] bool deferred) =>
        Gen.Select(Gen.Int[0, 3], Gen.Int[0, 3].Array[1, 8].Array[1, 8]).SampleAsync(async (initial, bursts) =>
        {
            using var source = new System.Reactive.Subjects.Subject<int>();
            var actual = new List<(bool Before, int Value)>();
            List<(bool Before, int Value)> expected = deferred ? [] : [(true, initial), (false, initial)];
            var sequencer = scheduled ? new ManualSequencer() : null;
            var factoryCalls = 0;
            using (var helper = new ObservableAsPropertyHelper<int>(
                source,
                value => actual.Add((false, value)),
                value => actual.Add((true, value)),
                () =>
                {
                    factoryCalls++;
                    return initial;
                },
                deferred,
                sequencer))
            {
                await Assert.That(helper.IsSubscribed).IsEqualTo(!deferred);
                await Assert.That(source.HasObservers).IsEqualTo(!deferred);
                await Assert.That(factoryCalls).IsEqualTo(deferred ? 0 : 1);
                await Assert.That(helper.Value).IsEqualTo(initial);
                await Assert.That(source.HasObservers).IsTrue();
                await Assert.That(factoryCalls).IsEqualTo(1);
                var last = initial;
                foreach (var burst in bursts)
                {
                    var before = last;
                    foreach (var value in burst)
                    {
                        source.OnNext(value);
                        if (last == value)
                        {
                            continue;
                        }

                        expected.Add((true, value));
                        expected.Add((false, value));
                        last = value;
                    }

                    if (sequencer is not null)
                    {
                        await Assert.That(helper.Value).IsEqualTo(before);
                        _ = sequencer.RunPending();
                    }

                    await Assert.That(helper.Value).IsEqualTo(last);
                }

                await Assert.That(factoryCalls).IsEqualTo(1);
            }

            source.OnNext(initial - 1);
            _ = sequencer?.RunPending();
            await Assert.That(source.HasObservers).IsFalse();
            await Assert.That(actual.SequenceEqual(expected)).IsTrue();
        });
}
