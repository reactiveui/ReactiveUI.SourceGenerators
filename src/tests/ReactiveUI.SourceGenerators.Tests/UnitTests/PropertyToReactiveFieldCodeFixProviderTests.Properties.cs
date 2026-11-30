// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Checks that the legacy reactive field fix keeps the property that callers use.</summary>
public sealed partial class PropertyToReactiveFieldCodeFixProviderTests
{
    /// <summary>The maximum length after the property's initial letter.</summary>
    private const int MaxNameTail = 10;

    /// <summary>Limits the number of in-memory analyzer and generator runs.</summary>
    private const int CompilationSamples = 40;

    /// <summary>Checks that a generated property replaces the original without breaking its callers.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task ConvertToField_LegacyLanguage_PreservesPropertyNameAndCompiles() =>
        Gen.Select(Gen.OneOf('A', 'É', 'Σ', '伊'), Gen.Char['a', 'z'].Array[0, MaxNameTail], Gen.Bool)
            .SampleAsync(
                static async (first, tail, escaped) =>
                {
                    var name = $"{first}{new string(tail)}";
                    var identifier = escaped ? $"@{name}" : name;
                    var source = PropertySource.Replace("IsVisible", identifier, StringComparison.Ordinal)
                        .Replace("public bool ", "[System.ComponentModel.Description(\"Observed\")]\npublic bool ", StringComparison.Ordinal)
                        .Replace("{ get; set; }", $"{{ get; set; }}\npublic bool Read() => {identifier};", StringComparison.Ordinal);
                    var fixedSource = await ApplyFix(source, LanguageVersion.CSharp12);

                    await Assert.That(GetErrorsAfterGeneration(fixedSource, LanguageVersion.CSharp12)).IsEmpty();
                    await Assert.That(fixedSource).Contains($"private bool _{char.ToLowerInvariant(first)}{new string(tail)}");
                    await Assert.That(fixedSource).Contains("[System.ComponentModel.Description(\"Observed\")]");
                },
                iter: CompilationSamples);

    /// <summary>Checks that a legacy fix does not rename a property the generator cannot recreate.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task ConvertToField_NamesThatDoNotRoundTrip_LeavesTheProperty() =>
        Gen.OneOf("@event", "ǅuro", "lowercase", "_item", "_1").SampleAsync(
            static async identifier =>
            {
                var source = PropertySource.Replace("IsVisible", identifier, StringComparison.Ordinal);
                var fixedSource = await ApplyFix(source, LanguageVersion.CSharp12);

                await Assert.That(fixedSource).IsEqualTo(source);
            },
            iter: CompilationSamples);
}
