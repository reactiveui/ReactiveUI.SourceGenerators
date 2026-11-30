// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Binding.GeneratedCode.TestModels.Scenarios;
using ReactiveUI.Binding.GeneratedCode.TestModels.TestModels;

namespace ReactiveUI.Binding.GeneratedCode.Tests.WhenAny;

/// <summary>Checks the generated observed-change selector against runtime and direct property reads.</summary>
public partial class WhenAnyTests
{
    /// <summary>Two independent edits reach the selector in the order they change the combined value.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task TwoProperties_InterleavedEdits_MatchRuntimeSelector() =>
        Gen.Select(Gen.Bool, Gen.Int[0, 3]).Array[1, 32].SampleAsync(static async steps =>
        {
            var generated = new TestViewModel();
            var runtime = new TestViewModel();
            var generatedValues = new List<string>();
            var runtimeValues = new List<string>();
            var expected = new List<string> { $"{runtime.Name}_{runtime.Age}" };
            using var generatedSubscription = WhenAnyScenarios.TwoProperties_NameAge(generated).Subscribe(generatedValues.Add);
            using var runtimeSubscription = runtime.WhenAnyUnsafe(
                static model => model.Name,
                static model => model.Age,
                static (name, age) => $"{name.Value}_{age.Value}").Subscribe(runtimeValues.Add);

            foreach (var (editName, value) in steps)
            {
                if (editName)
                {
                    var text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    generated.Name = text;
                    runtime.Name = text;
                }
                else
                {
                    generated.Age = value;
                    runtime.Age = value;
                }

                var current = $"{runtime.Name}_{runtime.Age}";
                if (expected[^1] != current)
                {
                    expected.Add(current);
                }
            }

            await Assert.That(generatedValues.SequenceEqual(expected)).IsTrue();
            await Assert.That(runtimeValues.SequenceEqual(expected)).IsTrue();
        });
}
