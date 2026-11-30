// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Binding.SourceGenerators.Helpers;
using ReactiveUI.Binding.SourceGenerators.Tests.Helpers;
using GeneratedRegex = System.Text.RegularExpressions.GeneratedRegexAttribute;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;
using Regex = System.Text.RegularExpressions.Regex;

namespace ReactiveUI.Binding.SourceGenerators.Tests;

/// <summary>Checks how the generator handles changed property names on types with limited visibility.</summary>
public partial class UnnameableTypeCallSiteTests
{
    /// <summary>The number of generated and analyzed compilations to sample.</summary>
    private const int CompilationSamples = 60;

    /// <summary>A hosted call on a protected nested type rather than a private one.</summary>
    private static readonly string ProtectedScenario = UnnameableTypeScenarios.HostedPrivateSource
        .Replace("public static partial class", "public partial class", StringComparison.Ordinal)
        .Replace("private sealed class", "protected sealed class", StringComparison.Ordinal);

    /// <summary>Checks that changing a valid property name does not alter whether a call site can be claimed.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task LimitedVisibility_RandomNames_CompilesOrReportsTheUnreachableType() =>
        Gen.Select(
            Gen.OneOf(
                (UnnameableTypeScenarios.HostedPrivateSource, true),
                (ProtectedScenario, true),
                (UnnameableTypeScenarios.UnhostablePrivateSource, false),
                (UnnameableTypeScenarios.FileLocalSource, false),
                (UnnameableTypeScenarios.FileLocalHost, false)),
            Gen.OneOf("@class", "@event", "État", "Read", "__value"),
            Gen.Bool).SampleAsync(
                static async (shape, name, intercept) =>
                {
                    var result = UnnameableTypeScenarios.Generate(OriginalPropertyName().Replace(shape.Item1, name), intercept);
                    if (shape.Item2 && intercept && InterceptableLocationReader.IsSupported)
                    {
                        await result.CompilationSucceeds();
                        await result.GeneratedSourceContains(WhenAnyValueDispatch, InterceptsAttribute);
                    }
                    else
                    {
                        await AssertReportedAsError(result);
                    }
                },
                iter: CompilationSamples);

    /// <summary>Finds the property's original identifier without matching other names.</summary>
    /// <returns>The identifier pattern.</returns>
    [GeneratedRegex(@"\bA\b")]
    private static partial Regex OriginalPropertyName();
}
