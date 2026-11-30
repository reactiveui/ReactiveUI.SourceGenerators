// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Binding.SourceGenerators.CodeGeneration;
using ReactiveUI.Binding.SourceGenerators.Tests.Helpers;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;

namespace ReactiveUI.Binding.SourceGenerators.Tests.CodeGeneration;

/// <summary>Compares overload signature grouping with a sequence model.</summary>
public partial class SignatureGroupingTests
{
    /// <summary>The most call sites that can share one group.</summary>
    private const int MaxCallSites = 32;

    /// <summary>Checks that groups and their members keep first-occurrence order.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Group_DuplicateSignatures_MatchesGroupBy() =>
        Gen.Select(Gen.OneOf("A", "AB", "B", "a", string.Empty, "B|"), Utf16TextGenerators.AnyText).Array[0, MaxCallSites]
            .SampleAsync(static async members =>
            {
                var sites = members.Select(static member => new CallSite(member.Item1, member.Item2)).ToArray();
                var expected = sites.GroupBy(static site => site.Key).ToArray();
                var actual = SignatureGrouping.Group(
                    sites,
                    static (writer, site) => _ = writer.Append(site.Key),
                    static (first, group) => new Group(first.Name, group));

                await Assert.That(actual.Count).IsEqualTo(expected.Length);
                for (var index = 0; index < expected.Length; index++)
                {
                    await Assert.That(actual[index].Key).IsEqualTo(expected[index].First().Name);
                    await Assert.That(actual[index].Members.SequenceEqual(expected[index])).IsTrue();
                }
            });
}
