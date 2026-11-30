// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Binding.SourceGenerators.Helpers;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;

namespace ReactiveUI.Binding.SourceGenerators.Tests.Helpers;

/// <summary>Checks namespace opt-in lists against dotted-name matching.</summary>
public partial class InterceptableLocationReaderTests
{
    /// <summary>The most entries in one compiler option.</summary>
    private const int MaxNamespaceCount = 10;

    /// <summary>Checks that only the full namespace or its dot-delimited parents opt in.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task IsOptedIn_RandomNamespaceLists_MatchesDottedPrefixModel() =>
        Gen.OneOf(Gen.OneOf(string.Empty, "  ", GeneratedNamespace, " ReactiveUI.Binding ", "ReactiveUI.Bind", "ReactiveUI.", $"{GeneratedNamespace}.Child"), Utf16TextGenerators.AnyText)
            .Array[0, MaxNamespaceCount].SampleAsync(static async entries =>
            {
                var names = string.Join(';', entries);
                var expected = names.Split(';').Select(static entry => entry.Trim()).Any(static entry =>
                    entry == GeneratedNamespace || GeneratedNamespace.StartsWith(entry + '.', StringComparison.Ordinal));

                await Assert.That(InterceptableLocationReader.IsOptedIn(WithNamespaces(names))).IsEqualTo(expected);
            });
}
