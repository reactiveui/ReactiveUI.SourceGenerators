// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using ReactiveUI.Binding.SourceGenerators.Tests.Helpers;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;

namespace ReactiveUI.Binding.SourceGenerators.Tests;

/// <summary>Checks helper names and file names across valid property and type declarations.</summary>
public partial class ObservableAsPropertyGeneratorTests
{
    /// <summary>Compile fewer samples than the properties that exercise pure helpers.</summary>
    private const int CompilationSamples = 60;

    /// <summary>The type declarations and their distinct CLR names.</summary>
    private static readonly (string Template, string MetadataName)[] Owners =
    [
        ("namespace A.B { public partial class Card { # } }", "A.B.Card"),
        ("namespace A { public partial class B<T> { public partial class Card { # } } }", "A.B`1+Card"),
        ("namespace A.B { public partial class Card<T> { # } }", "A.B.Card`1"),
        ("namespace A.B { public partial class Card<T, U> { # } }", "A.B.Card`2"),
        ("namespace A { public partial record Card { # } }", "A.Card"),
    ];

    /// <summary>Checks that each type gets one generated file and a valid helper for its property.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Generate_ValidPropertyNames_CompilesWithOneHelperPerType() =>
        Gen.Select(Gen.OneOf("Value", "@event", "@class", "ǅuro", "État", "_1", "item", "@required").Array[Owners.Length], Gen.Bool)
            .SampleAsync(
            static async (names, useReactiveRuntime) =>
            {
                var library = useReactiveRuntime ? "ReactiveUI.Binding.Reactive" : "ReactiveUI.Binding";
                var sources = Owners.Select((owner, index) => owner.Template.Replace("#", $"[ObservableAsProperty] public partial int {names[index]} {{ get; }}", StringComparison.Ordinal));
                var result = TestHelper.RunGenerator($"using {library};\n{string.Join('\n', sources)}", LanguageVersion.CSharp13, null, useReactiveRuntime);

                await result.CompilationSucceeds();
                await Assert.That(result.GeneratedSources.Keys.Count(static hint => hint.EndsWith(".ObservableAsProperties.g.cs", StringComparison.Ordinal)))
                    .IsEqualTo(Owners.Length);
                for (var index = 0; index < Owners.Length; index++)
                {
                    var property = names[index].TrimStart('@');
                    var helper = $"_{char.ToLowerInvariant(property[0])}{property[1..]}Helper";
                    var type = result.OutputCompilation.GetTypeByMetadataName(Owners[index].MetadataName);

                    await Assert.That(type?.GetMembers(helper).SingleOrDefault() is IFieldSymbol).IsTrue().Because(helper);
                }
            },
            iter: CompilationSamples);
}
