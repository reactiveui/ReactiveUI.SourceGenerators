// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

namespace ReactiveUI.Binding.Tests.Bindings;

/// <summary>Checks that sequencer callbacks keep the posted state and order.</summary>
public partial class SequencerViewThreadInvokerTests
{
    /// <summary>Every callback receives its original state once when the owning sequencer drains.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task Post_CallbackBursts_PreserveStateAndOrder() =>
        Gen.Int.Array[1, 32].SampleAsync(static async values =>
        {
            var sequencer = new AffineSequencer();
            var invoker = new OwnedTargetInvoker();
            var target = new OwnedTarget(sequencer);
            var actual = new List<int>();
            foreach (var value in values)
            {
                invoker.Post(target, state => actual.Add((int)state!), value);
            }

            await Assert.That(actual).IsEmpty();
            await Assert.That(sequencer.Inner.RunPending()).IsEqualTo(values.Length);
            await Assert.That(actual.SequenceEqual(values)).IsTrue();
            await Assert.That(sequencer.Inner.RunPending()).IsEqualTo(0);
        });
}
