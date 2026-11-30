// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using ReactiveUI.Binding.SourceGenerators.Generators;
using ReactiveUI.Binding.SourceGenerators.Helpers;
using ReactiveUI.Binding.SourceGenerators.Models;
using ReactiveUI.Binding.SourceGenerators.Tests.Helpers;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;

namespace ReactiveUI.Binding.SourceGenerators.Tests;

/// <summary>Property-based tests for <see cref="XamlMemberResolver"/> and the declarations file it feeds.</summary>
public class XamlMemberResolverTests
{
    /// <summary>The most elements one generated page names.</summary>
    private const int MaxElements = 5;

    /// <summary>A CLR namespace that holds nothing.</summary>
    private const string Missing = "Missing";

    /// <summary>How often a name is drawn from the pool rather than made up.</summary>
    private const int PoolWeight = 3;

    /// <summary>The page's code-behind class and the types its elements name.</summary>
    private const string Source = """
        namespace App
        {
            public partial class Page { public int Taken; }
        }

        namespace Ctl
        {
            public class Entry { }
        }

        namespace Ctl.Inner
        {
            public class Entry { }
        }
        """;

    /// <summary>The names an element is given, including text no identifier can hold.</summary>
    private static readonly string[] Names =
    [
        "Plain", "with space", "semi;colon", "class", "1digit", "é", "snake_case", "@verbatim", string.Empty, "a b;c", "Taken",
        "x\ny", "{brace}", "int", "_", "a.b", "a-b", "\u2028", "😀",
    ];

    /// <summary>Generates a name from the pool, or any text at all.</summary>
    private static readonly Gen<string> AnyName = Gen.Frequency((PoolWeight, Gen.OneOf(Names)), (1, Utf16TextGenerators.AnyText));

    /// <summary>The compilation the pages resolve in.</summary>
    private static readonly Compilation Compilation = CSharpCompilation.Create(
        "Probe",
        [CSharpSyntaxTree.ParseText(Source)],
        [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
        new(OutputKind.DynamicallyLinkedLibrary));

    /// <summary>Whatever names the elements carry, the declarations file parses, and a field is declared for exactly the names that are identifiers.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_ResolveAndWriteDeclarations_NeverWritesUnparseableDeclarations() =>
        AnyName.Array[0, MaxElements].SampleAsync(static async names =>
        {
            var elements = names.Select(static name => new XamlNamedElement(name, "private", "clr-namespace:Ctl", "Entry")).ToArray();
            var page = new XamlPage("App.Page", new(elements));

            var members = XamlMemberResolver.Resolve([page], Compilation, CancellationToken.None);
            var file = SourceGeneratorsCompilation.WriteDeclarations(members);
            var diagnostics = CSharpSyntaxTree.ParseText(file).GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error);

            var expected = names.Count(static name => name != "Taken" && SyntaxFacts.IsValidIdentifier(name) && SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None);
            await Assert.That(diagnostics.Count()).IsEqualTo(0);
            await Assert.That(members.Length).IsEqualTo(expected);
        });

    /// <summary>A CLR-namespace XML namespace resolves its type from the text after the prefix, ignoring any assembly clause.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_Resolve_ClrNamespaceIgnoresTheAssemblyClause() =>
        Gen.Select(Gen.OneOf("clr-namespace:", "using:"), Gen.OneOf("Ctl", "Ctl.Inner", Missing), Gen.OneOf(string.Empty, ";assembly=Probe")).SampleAsync(static async (prefix, clr, suffix) =>
        {
            var element = new XamlNamedElement("Field", "public", $"{prefix}{clr}{suffix}", "Entry");
            var members = XamlMemberResolver.Resolve([new("App.Page", new([element]))], Compilation, CancellationToken.None);

            await Assert.That(members.Length).IsEqualTo(clr == Missing ? 0 : 1);
            if (clr != Missing)
            {
                await Assert.That(members[0].Property).IsEqualTo($"public global::{clr}.Entry Field;");
            }
        });
}
