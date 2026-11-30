// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Binding.GeneratedCode.TestModels.Scenarios;
using ReactiveUI.Binding.GeneratedCode.TestModels.TestModels;

namespace ReactiveUI.Binding.GeneratedCode.Tests.WhenChanged;

/// <summary>Checks both observation timings against the values a setter reads and writes.</summary>
public partial class WhenChangingTests
{
    /// <summary>Generated and runtime observers agree on the distinct values a leaf mutation leaves and enters.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task DeepChain_LeafEdits_MatchBeforeAndAfterModels() =>
        Gen.Int[0, 3].Array[2, 32].SampleAsync(static async values =>
        {
            var generated = new BigViewModel();
            var runtime = new BigViewModel();
            var generatedBefore = new List<string>();
            var runtimeBefore = new List<string>();
            var generatedAfter = new List<string>();
            var runtimeAfter = new List<string>();
            var expectedBefore = new List<string> { generated.Address.City };
            var expectedAfter = new List<string> { generated.Address.City };

            using var generatedBeforeSubscription = WhenChangingScenarios.DeepChain_AddressCity(generated).Subscribe(generatedBefore.Add);
            using var runtimeBeforeSubscription = runtime.WhenChangingUnsafe(static node => node.Address.City).Subscribe(runtimeBefore.Add);
            using var generatedAfterSubscription = WhenChangedScenarios.DeepChain_AddressCity(generated).Subscribe(generatedAfter.Add);
            using var runtimeAfterSubscription = runtime.WhenChangedUnsafe(static node => node.Address.City).Subscribe(runtimeAfter.Add);

            foreach (var value in values)
            {
                var next = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
                var current = runtime.Address.City;
                if (current != next)
                {
                    if (expectedBefore[^1] != current)
                    {
                        expectedBefore.Add(current);
                    }

                    expectedAfter.Add(next);
                }

                generated.Address.City = next;
                runtime.Address.City = next;
            }

            await Assert.That(generatedBefore.SequenceEqual(expectedBefore)).IsTrue();
            await Assert.That(runtimeBefore.SequenceEqual(expectedBefore)).IsTrue();
            await Assert.That(generatedAfter.SequenceEqual(expectedAfter)).IsTrue();
            await Assert.That(runtimeAfter.SequenceEqual(expectedAfter)).IsTrue();
        });
}
