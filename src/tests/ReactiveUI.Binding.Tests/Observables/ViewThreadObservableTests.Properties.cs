// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Binding.Observables;
using ReactiveUI.Binding.Tests.TestModels;

namespace ReactiveUI.Binding.Tests.Observables;

/// <summary>Checks the observable against its single pending value contract.</summary>
public partial class ViewThreadObservableTests
{
    /// <summary>Inline values preserve order, each drain delivers its latest pending value, and disposal drops queued work.</summary>
    /// <param name="disposeWhileQueued">Whether to dispose the final queued value and terminal instead of draining them.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task Subscribe_MixedAccessAndDrains_PreservesLatestPendingValue(bool disposeWhileQueued) =>
        Gen.Select(Gen.Select(Gen.Int, Gen.Bool, Gen.Bool).Array[1, 32], Gen.Int, Gen.Bool).SampleAsync(async (steps, finalValue, fault) =>
        {
            var invoker = new StubViewThreadInvoker();
            using var source = new System.Reactive.Subjects.Subject<int>();
            var expected = new List<(int? Value, Exception? Error)>();
            var actual = new List<(int? Value, Exception? Error)>();
            var error = new InvalidOperationException("terminal");
            using (new ViewThreadObservable<int>(source, Target, invoker).Subscribe(
                value => actual.Add((value, null)),
                failure => actual.Add((null, failure)),
                () => actual.Add((null, null))))
            {
                int? pending = null;
                foreach (var (value, hasAccess, drain) in steps)
                {
                    invoker.HasAccess = hasAccess;
                    source.OnNext(value);
                    if (hasAccess && pending is null)
                    {
                        expected.Add((value, null));
                    }
                    else
                    {
                        pending = value;
                    }

                    await Assert.That(actual.SequenceEqual(expected)).IsTrue();
                    if (!drain)
                    {
                        continue;
                    }

                    invoker.RunPosted();
                    if (pending is int latest)
                    {
                        expected.Add((latest, null));
                        pending = null;
                    }

                    await Assert.That(actual.SequenceEqual(expected)).IsTrue();
                }

                invoker.HasAccess = false;
                source.OnNext(finalValue);
                Terminate(source, fault ? error : null);

                if (!disposeWhileQueued)
                {
                    invoker.RunPosted();
                    expected.Add((finalValue, null));
                    expected.Add((null, fault ? error : null));
                }
            }

            invoker.RunPosted();
            await Assert.That(actual.SequenceEqual(expected)).IsTrue();
        });

    /// <summary>Ends the upstream stream with either completion or an error.</summary>
    /// <param name="source">The upstream observer.</param>
    /// <param name="error">The terminal error, or null for completion.</param>
    private static void Terminate(System.Reactive.Subjects.Subject<int> source, Exception? error)
    {
        if (error is null)
        {
            source.OnCompleted();
            return;
        }

        source.OnError(error);
    }
}
