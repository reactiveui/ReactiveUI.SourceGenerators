// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Binding.ObservableForProperty;
using ReactiveUI.Binding.Tests.TestModels;

namespace ReactiveUI.Binding.Tests.ObservableForProperty;

/// <summary>Checks the reads and terminal signals of name-based observation.</summary>
public class ObservableForPropertySinkTests
{
    /// <summary>Notifications reread the property, and errors and completion reach the same subscriber.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task Subscribe_MixedValuesAndTerminals_MatchesReadsAndTerminal() =>
        Gen.Select(Gen.Int[-2, 2].Array[1, 16], Gen.Bool, Gen.Int[0, 2]).SampleAsync(static async (values, skipInitial, terminal) =>
        {
            var sender = new object();
            var expression = System.Linq.Expressions.Expression.Constant(sender);
            var notification = new ObservedChange<object, object?>(sender, expression, new object());
            using var source = new System.Reactive.Subjects.Subject<IObservedChange<object, object?>>();
            var observer = new RecordingObserver<IObservedChange<object, int>>(onNext: null);
            var current = values[0];
            var failRead = false;
            var error = new InvalidOperationException("property read failed");
            var sink = new ObservableForPropertySink<object, int>(
                sender,
                expression,
                source,
                () => failRead ? throw error : current,
                skipInitial,
                true);
            var expected = new List<int>();
            using var subscription = sink.Subscribe(observer);
            if (!skipInitial)
            {
                expected.Add(current);
            }

            foreach (var value in values)
            {
                current = value;
                source.OnNext(notification);
                if (expected.Count == 0 || expected[^1] != value)
                {
                    expected.Add(value);
                }
            }

            if (terminal == 0)
            {
                source.OnCompleted();
            }
            else if (terminal == 1)
            {
                source.OnError(error);
            }
            else
            {
                failRead = true;
                source.OnNext(notification);
            }

            await Assert.That(observer.Values.Select(static change => change.Value).SequenceEqual(expected)).IsTrue();
            await Assert.That(observer.Error).IsSameReferenceAs(terminal == 0 ? null : error);
            await Assert.That(observer.IsCompleted).IsEqualTo(terminal == 0);
        });
}
