// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Binding.Tests.TestModels;

namespace ReactiveUI.Binding.Tests.Bindings;

/// <summary>Checks an explicit sequencer's role in dispatching writes.</summary>
public partial class BindingSchedulerTests
{
    /// <summary>An explicit sequencer receives just the latest write in each burst.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task ObserveOnSequencer_Bursts_DeliverLatestOnlyOnDrain() =>
        Gen.Int.Array[1, 16].Array[1, 8].SampleAsync(static async bursts =>
        {
            using var source = new System.Reactive.Subjects.Subject<int>();
            var sequencer = new ManualSequencer();
            var observer = new RecordingObserver<int>(onNext: null);
            using var subscription = BindingSchedulers.ObserveOnSequencer(source, sequencer).Subscribe(observer);

            for (var index = 0; index < bursts.Length; index++)
            {
                foreach (var value in bursts[index])
                {
                    source.OnNext(value);
                }

                await Assert.That(observer.Values).Count().IsEqualTo(index);
                await Assert.That(sequencer.RunPending()).IsEqualTo(1);
                await Assert.That(observer.Values[^1]).IsEqualTo(bursts[index][^1]);
            }
        });
}
