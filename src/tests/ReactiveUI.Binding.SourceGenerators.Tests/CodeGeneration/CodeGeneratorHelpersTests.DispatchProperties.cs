// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Binding.SourceGenerators.CodeGeneration;
using ReactiveUI.Binding.SourceGenerators.Tests.Helpers;
using CultureInfo = System.Globalization.CultureInfo;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;

namespace ReactiveUI.Binding.SourceGenerators.Tests.CodeGeneration;

/// <summary>Checks how the generator names and selects dispatch workers.</summary>
public partial class CodeGeneratorHelpersTests
{
    /// <summary>The most parts in a call site's dispatch key.</summary>
    private const int MaxKeyParts = 8;

    /// <summary>The most call sites in one overload.</summary>
    private const int MaxDispatchSites = 32;

    /// <summary>The size of the alphabet used to make repeated call sites common.</summary>
    private const int DispatchAlphabetSize = 4;

    /// <summary>FNV-1a's initial 32-bit value.</summary>
    private const uint FnvOffset = 2_166_136_261;

    /// <summary>FNV-1a's 32-bit multiplier.</summary>
    private const uint FnvMultiplier = 16_777_619;

    /// <summary>The number of hex digits in the generated suffix.</summary>
    private const int SuffixLength = 16;

    /// <summary>The number of path segments kept in a dispatch suffix.</summary>
    private const int SuffixPathSegments = 2;

    /// <summary>Checks the stable hash against FNV-1a over UTF-16 code units.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task StableStringHash_AnyText_MatchesFnv() =>
        Utf16TextGenerators.AnyText.SampleAsync(static async text =>
        {
            var expected = text.Aggregate(FnvOffset, static (hash, character) => unchecked((hash ^ character) * FnvMultiplier));

            await Assert.That(CodeGeneratorHelpers.StableStringHash(text)).IsEqualTo(unchecked((int)expected));
        });

    /// <summary>Checks that hashing parts directly gives the same method name as hashing the joined text.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task ComputeStableMethodSuffix_RandomParts_MatchesJoinedText() =>
        Gen.Select(Utf16TextGenerators.AnyText, Utf16TextGenerators.AnyText, Gen.Int, Utf16TextGenerators.AnyText.Array[0, MaxKeyParts])
            .SampleAsync(static async (type, path, line, parts) =>
            {
                var suffix = CodeGeneratorHelpers.ComputeStableMethodSuffix(type, path, line, new EquatableArray<string>(parts));

                await Assert.That(suffix).IsEqualTo(CodeGeneratorHelpers.ComputeStableMethodSuffix(type, path, line, string.Join('|', parts)));
                await Assert.That(suffix.Length).IsEqualTo(SuffixLength);
                await Assert.That(suffix[0] is >= '0' and <= '7' && suffix.All(static c => c is >= '0' and <= '9' or >= 'A' and <= 'F')).IsTrue();
            });

    /// <summary>Checks that the file suffix keeps the final two segments, including empty segments.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task ComputePathSuffix_RandomSeparators_MatchesSplitPath() =>
        Gen.Select(
            Gen.Select(Utf16TextGenerators.PlainText, Gen.OneOf('/', '\\')).Array[0, MaxKeyParts],
            Utf16TextGenerators.PlainText,
            Gen.OneOf('/', '\\'))
            .SampleAsync(static async (segments, tail, rootSeparator) =>
            {
                var path = string.Concat(segments.Select(static segment => segment.Item1 + segment.Item2)) + tail;
                var expected = string.Join('/', path.Replace('\\', '/').Split('/').TakeLast(SuffixPathSegments));

                await Assert.That(CodeGeneratorHelpers.ComputePathSuffix(path)).IsEqualTo(expected);
                await Assert.That(CodeGeneratorHelpers.ComputePathSuffix(rootSeparator + tail)).IsEqualTo($"/{tail}");
            });

    /// <summary>Checks that each dispatch key keeps its first site and that unique sites are not copied.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task CollapseIndistinguishableCallSites_RepeatedKeys_MatchesDistinctBy() =>
        Gen.Select(Gen.Int[0, DispatchAlphabetSize], Gen.OneOf("x", "y", "X", string.Empty)).Array[0, MaxDispatchSites]
            .SampleAsync(static async keys =>
            {
                var sites = keys.Select(static (key, index) => (Key: key, Index: index)).ToArray();
                var expected = sites.DistinctBy(static site => site.Key).ToArray();
                var withText = CodeGeneratorHelpers.CollapseIndistinguishableCallSites(sites, static site => site.Key.Item1 + site.Key.Item2);
                var withParts = CodeGeneratorHelpers.CollapseIndistinguishableCallSites(
                    sites,
                    static site => new EquatableArray<string>([site.Key.Item1.ToString(CultureInfo.InvariantCulture), site.Key.Item2]));

                await Assert.That(withText.SequenceEqual(expected)).IsTrue();
                await Assert.That(withParts.SequenceEqual(expected)).IsTrue();
                await Assert.That(ReferenceEquals(sites, withText)).IsEqualTo(sites.Length == expected.Length);
                await Assert.That(ReferenceEquals(sites, withParts)).IsEqualTo(sites.Length == expected.Length);
            });
}
