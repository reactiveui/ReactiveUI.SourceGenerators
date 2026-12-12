// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Binding.Observables;

namespace ReactiveUI.Binding.Tests.Observables;

/// <summary>Checks how pre-change values depend on the announced property name.</summary>
public partial class PropertyChangingObservableTests
{
    /// <summary>Each matching notification reads the value the setter is about to replace, even if it repeats.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task Subscribe_MixedNotificationNames_CapturesTheBeforeValue() =>
        Gen.Select(Gen.OneOf(nameof(ManualTestViewModel.Name), "Other", null, string.Empty), Gen.Bool)
        .Array[1, 32].SampleAsync(static async steps =>
        {
            var source = new ManualTestViewModel();
            var actual = new List<string>();
            var expected = new List<string> { source.Name };
            using (new PropertyChangingObservable<string>(
                source,
                nameof(ManualTestViewModel.Name),
                static item => ((ManualTestViewModel)item).Name).Subscribe(actual.Add))
            {
                foreach (var (name, alternate) in steps)
                {
                    if (string.IsNullOrEmpty(name) || name == nameof(ManualTestViewModel.Name))
                    {
                        expected.Add(source.Name);
                    }

                    source.RaisePropertyChanging(name, beforeRaise: null);
                    source.Name = alternate ? "next" : "other";
                }
            }

            source.RaisePropertyChanging(null, beforeRaise: null);
            await Assert.That(actual.SequenceEqual(expected)).IsTrue();
        });
}
