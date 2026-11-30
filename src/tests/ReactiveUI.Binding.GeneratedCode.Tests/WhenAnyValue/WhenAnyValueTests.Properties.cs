// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Binding.GeneratedCode.TestModels.Scenarios;
using ReactiveUI.Binding.GeneratedCode.TestModels.TestModels;

namespace ReactiveUI.Binding.GeneratedCode.Tests.WhenAnyValue;

/// <summary>Compares generated and runtime observations with ordered traces.</summary>
public partial class WhenAnyValueTests
{
    /// <summary>Generated and runtime chains skip broken links, follow replacement nodes and stop at disposal.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task GrandchildName_MutationScripts_MatchReachableDistinctValues() =>
        Gen.Select(Gen.Int[0, 3], Gen.Bool, Gen.Bool).Array[2, 32].SampleAsync(static async steps =>
        {
            TestViewModel[] generatedParents = [new() { Child = new() }, new()];
            TestViewModel[] runtimeParents = [new() { Child = new() }, new()];
            var generated = new HostTestFixture { Child = generatedParents[0] };
            var runtime = new HostTestFixture { Child = runtimeParents[0] };
            var generatedValues = new List<string>();
            var runtimeValues = new List<string>();
            var expected = new List<string> { runtimeParents[0].Child!.Name };
            const int halves = 2;
            var disposalIndex = steps.Length / halves;
            using (WhenAnyValueScenarios.DeepChain_GrandchildName(generated).Subscribe(generatedValues.Add))
            using (runtime.WhenAnyValueUnsafe(static node => node.Child!.Child!.Name).Subscribe(runtimeValues.Add))
            {
                generated.Child = null;
                runtime.Child = null;
                generated.Child = generatedParents[0];
                runtime.Child = runtimeParents[0];

                for (var index = 0; index < disposalIndex; index++)
                {
                    var (operation, alternate, replacement) = steps[index];
                    Apply(generated, generatedParents, operation, alternate, replacement);
                    Apply(runtime, runtimeParents, operation, alternate, replacement);
                    if (runtime.Child?.Child?.Name is { } name && expected[^1] != name)
                    {
                        expected.Add(name);
                    }
                }
            }

            for (var index = disposalIndex; index < steps.Length; index++)
            {
                var (operation, alternate, replacement) = steps[index];
                Apply(generated, generatedParents, operation, alternate, replacement);
                Apply(runtime, runtimeParents, operation, alternate, replacement);
            }

            await Assert.That(generatedValues.SequenceEqual(expected)).IsTrue();
            await Assert.That(runtimeValues.SequenceEqual(expected)).IsTrue();
        });

    /// <summary>Four independent inputs combine identically in generated and runtime paths after each distinct edit.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task WithSelector_FourPropertyScripts_MatchLatestValues() =>
        Gen.Select(Gen.Int[0, 3], Gen.Int[0, 3]).Array[1, 32].SampleAsync(static async steps =>
        {
            var generated = new BigViewModel();
            var runtime = new BigViewModel();
            var generatedValues = new List<string>();
            var runtimeValues = new List<string>();
            var expected = new List<string> { Project(runtime) };
            using var generatedSubscription = WhenAnyValueExtendedScenarios.WithSelector_FourProperties(generated).Subscribe(generatedValues.Add);
            using var runtimeSubscription = runtime.WhenAnyValueUnsafe(
                static model => model.Prop1,
                static model => model.Prop2,
                static model => model.Prop3,
                static model => model.Prop4,
                static (first, second, third, fourth) => $"{first}_{second}_{third}_{fourth}").Subscribe(runtimeValues.Add);

            foreach (var (property, value) in steps)
            {
                Assign(generated, property, value);
                Assign(runtime, property, value);
                var current = Project(runtime);
                if (expected[^1] != current)
                {
                    expected.Add(current);
                }
            }

            await Assert.That(generatedValues.SequenceEqual(expected)).IsTrue();
            await Assert.That(runtimeValues.SequenceEqual(expected)).IsTrue();
        });

    /// <summary>Replaces or clears a link, or changes a grandchild on an attached or detached parent.</summary>
    /// <param name="host">The root of the chain.</param>
    /// <param name="parents">The interchangeable parents, including detached ones.</param>
    /// <param name="operation">The kind of mutation.</param>
    /// <param name="alternate">Whether the mutation selects the second parent.</param>
    /// <param name="replacement">Whether to replace a value instead of clearing it.</param>
    private static void Apply(HostTestFixture host, TestViewModel[] parents, int operation, bool alternate, bool replacement)
    {
        var parent = parents[alternate ? 1 : 0];
        switch (operation)
        {
            case 0:
            {
                host.Child = replacement ? parent : null;
                break;
            }

            case 1:
            {
                parent.Child = replacement ? new() { Name = "initial" } : null;
                break;
            }

            default:
            {
                if (parent.Child is { } leaf)
                {
                    leaf.Name = replacement ? "edited" : "initial";
                }

                break;
            }
        }
    }

    /// <summary>Changes one of the four inputs selected by the generated observation.</summary>
    /// <param name="model">The input graph to mutate.</param>
    /// <param name="property">The zero-based input to change.</param>
    /// <param name="value">The source value for the selected property.</param>
    private static void Assign(BigViewModel model, int property, int value)
    {
        const int thirdPropertyIndex = 2;
        switch (property)
        {
            case 0:
            {
                model.Prop1 = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
                break;
            }

            case 1:
            {
                model.Prop2 = value;
                break;
            }

            case thirdPropertyIndex:
            {
                model.Prop3 = value;
                break;
            }

            default:
            {
                model.Prop4 = value != 0;
                break;
            }
        }
    }

    /// <summary>Reads the fixture directly instead of subscribing to another stream.</summary>
    /// <param name="model">The current state.</param>
    /// <returns>The combined value the callback should receive.</returns>
    private static string Project(BigViewModel model) => $"{model.Prop1}_{model.Prop2}_{model.Prop3}_{model.Prop4}";
}
