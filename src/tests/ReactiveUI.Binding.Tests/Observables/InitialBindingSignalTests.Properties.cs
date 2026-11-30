// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Binding.Observables;

namespace ReactiveUI.Binding.Tests.Observables;

/// <summary>Checks how stream attachment separates snapshots from later notifications.</summary>
public partial class InitialBindingSignalTests
{
    /// <summary>One initial signal replaces the entire attachment burst, while later signals and the terminal keep their order.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task Subscribe_ArbitraryAttachmentBursts_OnlyRetainsLaterValues() =>
        Gen.Select(Gen.Bool.Array[1, 16], Gen.Bool.Array[1, 16], Gen.Bool).SampleAsync(static async (snapshots, values, fault) =>
        {
            using var notifications = new System.Reactive.Subjects.Subject<bool>();
            var trace = new List<string>();
            var error = new InvalidOperationException("source failed");
            var source = Observable.Create<bool>(observer =>
            {
                foreach (var snapshot in snapshots)
                {
                    observer.OnNext(snapshot);
                }

                return notifications.Subscribe(observer);
            });

            using var subscription = new InitialBindingSignal(source).Subscribe(
                value => trace.Add(value ? "true" : "false"),
                failure => trace.Add(failure.Message),
                () => trace.Add("completed"));
            foreach (var value in values)
            {
                notifications.OnNext(value);
            }

            if (fault)
            {
                notifications.OnError(error);
            }
            else
            {
                notifications.OnCompleted();
            }

            notifications.OnNext(false);
            notifications.OnCompleted();
            var expected = new List<string> { "true" };
            expected.AddRange(values.Select(static value => value ? "true" : "false"));
            expected.Add(fault ? error.Message : "completed");
            await Assert.That(trace.SequenceEqual(expected)).IsTrue();
        });
}
