// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

namespace ReactiveUI.Binding.Tests.Mixins;

/// <summary>Checks switching away from detached and missing observable properties.</summary>
public partial class ObservedPropertyTests
{
    /// <summary>Only the current inner stream can emit, and switching to null suppresses both streams.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task Switch_InterleavedSelectionAndUpdates_MatchesCurrentInnerStream() =>
        Gen.Select(Gen.Int[-1, 1], Gen.Bool, Gen.Bool).Array[1, 32].SampleAsync(static async steps =>
        {
            using var first = new System.Reactive.Subjects.Subject<string>();
            using var second = new System.Reactive.Subjects.Subject<string>();
            System.Reactive.Subjects.Subject<string>[] inners = [first, second];
            var person = new Person { Messages = first };
            var actual = new List<string>();
            var expected = new List<string> { Ada };
            var active = 0;
            using (ObservedProperty.Create(person, static item => item.Messages, static item => item.Messages).Switch().Subscribe(actual.Add))
            {
                first.OnNext(Ada);
                foreach (var (selection, choose, alternate) in steps)
                {
                    if (choose)
                    {
                        active = selection;
                        person.Messages = active < 0 ? null : inners[active];
                    }
                    else
                    {
                        var publisher = alternate ? 1 : 0;
                        var value = alternate ? Grace : Ada;
                        inners[publisher].OnNext(value);
                        if (active == publisher)
                        {
                            expected.Add(value);
                        }
                    }
                }
            }

            first.OnNext(Grace);
            second.OnNext(Ada);
            await Assert.That(first.HasObservers).IsFalse();
            await Assert.That(second.HasObservers).IsFalse();
            await Assert.That(actual.SequenceEqual(expected)).IsTrue();
        });
}
