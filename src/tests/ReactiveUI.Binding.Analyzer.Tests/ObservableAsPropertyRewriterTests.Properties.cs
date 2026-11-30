// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using Microsoft.CodeAnalysis.CSharp;
using ReactiveUI.Binding.Analyzer.CodeFixes;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;

namespace ReactiveUI.Binding.Analyzer.Tests;

/// <summary>Model checks for the field and helper names used by the observable property migration.</summary>
public class ObservableAsPropertyRewriterTests
{
    /// <summary>The longest generated name body.</summary>
    private const int MaxNameLength = 8;

    /// <summary>The member prefix stripped as a unit.</summary>
    private const string MemberPrefix = "m_";

    /// <summary>The field naming conventions to exercise.</summary>
    private static readonly string[] Prefixes = [string.Empty, "_", "__", "m_", "m_m_", "_m_"];

    /// <summary>Letters, digits, underscores and combining marks used in field names.</summary>
    private static readonly char[] NameCharacters = ['a', 'G', 'z', '0', '7', '_', 'ß', 'ǆ', 'İ', 'Ж', '\u0301'];

    /// <summary>Property names agree with the attribute generator, including names whose stem cannot start an identifier.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_PropertyNameFromField_UsesTheGeneratorNamingRule() =>
        Gen.Select(Gen.OneOf(Prefixes), Gen.OneOf(NameCharacters).Array[0, MaxNameLength])
            .Select(static (prefix, tail) => prefix + new string(tail))
            .Where(static name => SyntaxFacts.IsValidIdentifier(name) && SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None)
            .SampleAsync(static async name =>
            {
                var stem = name.StartsWith(MemberPrefix, StringComparison.Ordinal) ? name[MemberPrefix.Length..] : name.TrimStart('_');
                var expected = stem.Length == 0 || !SyntaxFacts.IsIdentifierStartCharacter(stem[0])
                    ? name
                    : $"{char.ToUpperInvariant(stem[0])}{stem[1..]}";
                var property = ObservableAsPropertyRewriter.PropertyNameFromField(name);
                await Assert.That(property).IsEqualTo(expected);

                var helper = ObservableAsPropertyRewriter.HelperName(property);
                await Assert.That(helper).IsEqualTo($"_{char.ToLowerInvariant(expected[0])}{expected[1..]}Helper");
                await Assert.That(SyntaxFacts.IsValidIdentifier(helper)).IsTrue();
            });
}
