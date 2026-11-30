// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Binding.Observables;

namespace ReactiveUI.Binding.Tests.Observables;

/// <summary>Checks event-backed values and event handler ownership.</summary>
public partial class EventObservableTests
{
    /// <summary>The stream reads only notified values and releases exactly its own handler on disposal.</summary>
    /// <param name="distinct">Whether to filter consecutive equal values.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task Subscribe_OptionalEvents_MatchesNotifiedValues(bool distinct) =>
        Gen.Select(Gen.Int[-2, 2], Gen.Select(Gen.Int[-2, 2], Gen.Bool).Array[1, 32]).SampleAsync(async (initial, steps) =>
        {
            var value = initial;
            EventHandler baseline = static (_, _) => { };
            var handler = baseline;
            var actual = new List<int>();
            var expected = new List<int> { initial };
            using (new EventObservable<int>(add => handler += add, remove => handler -= remove, () => value, distinct).Subscribe(actual.Add))
            {
                foreach (var (next, notify) in steps)
                {
                    value = next;
                    if (!notify)
                    {
                        continue;
                    }

                    handler?.Invoke(null, EventArgs.Empty);
                    if (!distinct || expected[^1] != value)
                    {
                        expected.Add(value);
                    }
                }
            }

            await Assert.That(handler).IsSameReferenceAs(baseline);
            await Assert.That(actual.SequenceEqual(expected)).IsTrue();
        });
}
