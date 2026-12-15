// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Binding.Observables;
using ReactiveUI.Binding.Tests.TestModels;

namespace ReactiveUI.Binding.Tests.Observables;

/// <summary>Checks which notification names cause a property read.</summary>
public partial class PropertyObservableTests
{
    /// <summary>Matching and wildcard notifications deliver current values, with repeats filtered only when requested.</summary>
    /// <param name="distinct">Whether consecutive equal values are suppressed.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task Subscribe_MixedNotificationNames_MatchesApplicableValues(bool distinct) =>
        Gen.Select(Gen.OneOf(nameof(ManualTestViewModel.Name), "Other", null, string.Empty), Gen.Bool)
        .Array[1, 32].SampleAsync(async steps =>
        {
            var source = new ManualTestViewModel();
            var actual = new List<string>();
            var expected = new List<string> { source.Name };
            using (new PropertyObservable<string>(
                source,
                nameof(ManualTestViewModel.Name),
                static item => ((ManualTestViewModel)item).Name,
                distinct).Subscribe(actual.Add))
            {
                foreach (var (name, alternate) in steps)
                {
                    var value = alternate ? "next" : "other";
                    source.Name = value;
                    source.RaisePropertyChanged(name, beforeRaise: null);
                    if ((string.IsNullOrEmpty(name) || name == nameof(ManualTestViewModel.Name))
                        && (!distinct || expected[^1] != value))
                    {
                        expected.Add(value);
                    }
                }
            }

            source.Name = "after disposal";
            source.RaisePropertyChanged(null, beforeRaise: null);
            await Assert.That(actual.SequenceEqual(expected)).IsTrue();
        });

    /// <summary>Disposing the raw notifier twice prevents even a previously captured handler from delivering.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task NotifyPropertyChangedObservable_DisposeDuringRaise_DropsCapturedNotification() =>
        Gen.OneOf(nameof(ManualTestViewModel.Name), null, string.Empty).SampleAsync(static async name =>
        {
            var source = new ManualTestViewModel();
            var expression = System.Linq.Expressions.Expression.Constant(source);
            var observer = new RecordingObserver<IObservedChange<object, object?>>(onNext: null);
            var signal = new NotifyPropertyChangedObservable(source, expression, nameof(ManualTestViewModel.Name), false);
            var subscription = signal.Subscribe(observer);
            source.RaisePropertyChanged(name, beforeRaise: null);
            source.RaisePropertyChanged(name, subscription.Dispose);
            subscription.Dispose();

            await Assert.That(observer.Values).Count().IsEqualTo(1);
            await Assert.That(observer.Values[0].Sender).IsSameReferenceAs(source);
            await Assert.That(observer.Values[0].Expression).IsSameReferenceAs(expression);
        });
}
