// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Binding.SourceGenerators.Helpers;
using ReactiveUI.Binding.SourceGenerators.Models;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;
using StringBuilder = System.Text.StringBuilder;

namespace ReactiveUI.Binding.SourceGenerators.Tests;

/// <summary>Property-based tests for <see cref="XamlPageReader"/>.</summary>
public class XamlPageReaderTests
{
    /// <summary>The 2006 XAML language namespace.</summary>
    private const string Namespace2006 = "http://schemas.microsoft.com/winfx/2006/xaml";

    /// <summary>The 2009 XAML language namespace.</summary>
    private const string Namespace2009 = "http://schemas.microsoft.com/winfx/2009/xaml";

    /// <summary>The accessibility a field gets when the page names none.</summary>
    private const string DefaultAccessibility = "private";

    /// <summary>The most elements one generated page holds.</summary>
    private const int MaxElements = 14;

    /// <summary>The most characters of hostile text one test draws.</summary>
    private const int MaxFragments = 12;

    /// <summary>The most type arguments one root names.</summary>
    private const int MaxTypeArguments = 4;

    /// <summary>The most spaces written around a type argument.</summary>
    private const int MaxPadding = 2;

    /// <summary>A name the pages give elements.</summary>
    private const string Alpha = "Alpha";

    /// <summary>A second name the pages give elements.</summary>
    private const string Beta = "Beta";

    /// <summary>The ways an element can be named: its <c>x:Name</c>, its <c>Name</c>, and whether it names type arguments.</summary>
    private static readonly (string? XName, string? Plain, bool Generic)[] NameShapes =
    [
        (null, null, false),
        (Alpha, null, false),
        (null, Beta, false),
        (" ", null, false),
        (string.Empty, Beta, false),
        (Alpha, Beta, false),
        (Alpha, null, true),
        (null, " ", false),
    ];

    /// <summary>The element names the generated pages use; the property element and the templates are skipped by the reader.</summary>
    private static readonly string[] Tags =
        ["Button", "Entry", "Grid.Rows", "DataTemplate", "ControlTemplate", "Label", "Stack.Children", "ItemsPanelTemplate", "Border"];

    /// <summary>The <c>x:FieldModifier</c> spellings the generated pages use, with the accessibility each means.</summary>
    private static readonly (string Spelling, string? Expected)[] ModifierModel =
    [
        ("public", "public"),
        ("PUBLIC", "public"),
        (" Public ", "public"),
        ("internal", "internal"),
        ("NotPublic", "internal"),
        ("assembly", "internal"),
        ("protected", "protected"),
        ("Family", "protected"),
        ("ProtectedInternal", "protected internal"),
        ("protected internal", "protected internal"),
        ("FamOrAssem", "protected internal"),
        ("PrivateProtected", "private protected"),
        ("private protected", "private protected"),
        ("FamAndAssem", "private protected"),
        ("private", "private"),
        ("Bogus", null),
        (string.Empty, null),
        ("   ", null),
        ("publicc", null),
    ];

    /// <summary>The pieces hostile documents are built from.</summary>
    private static readonly string[] Fragments =
    [
        "<", ">", "</", "/>", $"<a x:Class=\"C\" xmlns:x=\"{Namespace2006}\">", "</a>", "<!DOCTYPE a [<!ENTITY e \"v\">]>",
        "<!DOCTYPE a [<!ENTITY x SYSTEM \"file:///does/not/exist\">]>", "&e;", "&x;", "&#0;", "&#xD800;", "<![CDATA[", "]]>",
        "x:Name=\"", "\"", "\0", "\uD800", "<?xml version=\"1.0\"?>", "<!--", "-->", "xmlns:x=\"", "<a/>", "\n", " ", "é",
    ];

    /// <summary>Generates one element of a page: its tag, parent, how it is named, its modifier and whether it is generic.</summary>
    private static readonly Gen<(int Tag, int ParentSeed, int NameKind, int Modifier)> Nodes =
        Gen.Select(Gen.Int[0, Tags.Length - 1], Gen.Int, Gen.Int[0, NameShapes.Length - 1], Gen.Int[0, ModifierModel.Length - 1]);

    /// <summary>The kinds of text a generated type argument holds.</summary>
    private enum ArgumentPrefix
    {
        /// <summary>No prefix, so the default namespace.</summary>
        None = 0,

        /// <summary>A declared prefix.</summary>
        A = 1,

        /// <summary>A second declared prefix.</summary>
        B = 2,

        /// <summary>A prefix nothing declares.</summary>
        Unknown = 3,

        /// <summary>An empty prefix before a colon.</summary>
        Empty = 4,
    }

    /// <summary>Parsing never throws, whatever the text holds, and a page it returns names a class.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_Parse_NeverThrowsForHostileText() =>
        Gen.Select(Gen.OneOf(Fragments).Array[0, MaxFragments], Gen.Bool).SampleAsync(static async (parts, readsName) =>
        {
            var text = string.Concat(parts);
            var page = default(XamlPage);

            await Assert.That(() => page = XamlPageReader.Parse(text, readsName, DefaultAccessibility)).ThrowsNothing();
            if (page is not null)
            {
                await Assert.That(page.ClassName.Length).IsGreaterThan(0);
            }
        });

    /// <summary>Arbitrary characters never make parsing throw either.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_Parse_NeverThrowsForRandomCharacters() =>
        Gen.Char.Array[0, MaxElements * MaxElements].SampleAsync(static async characters =>
            await Assert.That(() => XamlPageReader.Parse(new(characters), true, DefaultAccessibility)).ThrowsNothing());

    /// <summary>The named elements match a model of the reading rules, in document order, under either language namespace.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_Parse_NamedElementsMatchTheModelUnderBothNamespaces() =>
        Gen.Select(Nodes.Array[0, MaxElements], Gen.Bool).SampleAsync(static async (nodes, readsName) =>
        {
            var expected = Model(nodes, readsName);
            var page2006 = XamlPageReader.Parse(Document(nodes, Namespace2006, string.Empty), readsName, DefaultAccessibility);
            var page2009 = XamlPageReader.Parse(Document(nodes, Namespace2009, string.Empty), readsName, DefaultAccessibility);

            await Assert.That(page2006).IsNotNull();
            await Assert.That(page2006!.Elements.ToArray()).IsEquivalentTo(expected);
            await Assert.That(page2009).IsEqualTo(page2006);
        });

    /// <summary>Without an <c>x:Class</c> there is no page.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_Parse_WithoutAClass_ReturnsNull() =>
        Nodes.Array[0, MaxElements].SampleAsync(static async nodes =>
        {
            var text = Document(nodes, Namespace2006, string.Empty).Replace("x:Class=\"App.P\"", string.Empty, StringComparison.Ordinal);

            await Assert.That(XamlPageReader.Parse(text, true, DefaultAccessibility)).IsNull();
        });

    /// <summary>The accessibility of a modifier follows a model table, in any case and with any surrounding space.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_Accessibility_MatchesTheModelTable() =>
        Gen.Select(Gen.Int[0, ModifierModel.Length - 1], Gen.Bool, Gen.OneOf("private", "internal", "x")).SampleAsync(static async (index, upper, fallback) =>
        {
            var (spelling, expected) = ModifierModel[index];
            var written = upper ? spelling.ToUpperInvariant() : spelling.ToLowerInvariant();

            await Assert.That(XamlPageReader.Accessibility(written, fallback)).IsEqualTo(expected ?? fallback);
            await Assert.That(XamlPageReader.Accessibility(null, fallback)).IsEqualTo(fallback);
        });

    /// <summary>The root's type arguments resolve to the right arity, or the root is dropped when one cannot be read.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_Parse_TypeArguments_ResolveOrDropTheRoot() =>
        Gen.Select(
                Gen.Select(Gen.Enum<ArgumentPrefix>(), Gen.Bool, Gen.Int[0, MaxPadding], Gen.Int[0, MaxPadding]).Array[1, MaxTypeArguments],
                Gen.OneOf(Namespace2006, Namespace2009))
            .SampleAsync(static async (arguments, languageNamespace) =>
            {
                var expected = new List<XamlTypeReference>();
                var usable = true;
                var written = new List<string>();
                foreach (var (prefix, hasName, before, after) in arguments)
                {
                    var name = hasName ? "T" : string.Empty;
                    var (text, xmlNamespace) = prefix switch
                    {
                        ArgumentPrefix.None => (name, "urn:def"),
                        ArgumentPrefix.A => ($"a:{name}", "urn:a"),
                        ArgumentPrefix.B => ($"b:{name}", "urn:b"),
                        ArgumentPrefix.Unknown => ($"u:{name}", null),
                        _ => ($":{name}", null),
                    };
                    written.Add($"{new string(' ', before)}{text}{new string(' ', after)}");
                    usable &= hasName && xmlNamespace is not null;
                    if (usable)
                    {
                        expected.Add(new(xmlNamespace!, name, new([])));
                    }
                }

                var document = $"<Page xmlns=\"urn:def\" xmlns:a=\"urn:a\" xmlns:b=\"urn:b\" xmlns:x=\"{languageNamespace}\" x:Class=\"App.P\" x:TypeArguments=\"{string.Join(",", written)}\" />";
                var page = XamlPageReader.Parse(document, false, DefaultAccessibility);

                await Assert.That(page).IsNotNull();
                if (usable)
                {
                    await Assert.That(page!.Root).IsNotNull();
                    await Assert.That(page.Root!.TypeArguments.ToArray()).IsEquivalentTo(expected);
                    await Assert.That(page.Root.TypeName).IsEqualTo("Page");
                }
                else
                {
                    await Assert.That(page!.Root).IsNull();
                }
            });

    /// <summary>Builds the elements a model of the reading rules expects, from the same generated nodes the document is written from.</summary>
    /// <param name="nodes">The generated elements.</param>
    /// <param name="readsName">Whether a plain <c>Name</c> names an element.</param>
    /// <returns>The elements, in document order.</returns>
    private static XamlNamedElement[] Model((int Tag, int ParentSeed, int NameKind, int Modifier)[] nodes, bool readsName)
    {
        var parents = Parents(nodes);
        var result = new List<XamlNamedElement>();
        Visit(-1);
        return [.. result];

        void Visit(int index)
        {
            for (var i = 0; i < nodes.Length; i++)
            {
                if (parents[i] != index)
                {
                    continue;
                }

                var tag = Tags[nodes[i].Tag];
                if (tag.EndsWith("Template", StringComparison.Ordinal))
                {
                    continue;
                }

                var (xName, plain, generic) = NameParts(nodes[i].NameKind);
                var name = generic ? null : xName ?? (readsName ? plain : null);
                if (!tag.Contains('.') && !string.IsNullOrWhiteSpace(name))
                {
                    var (_, expected) = ModifierModel[nodes[i].Modifier];
                    result.Add(new(name, expected ?? DefaultAccessibility, string.Empty, tag));
                }

                Visit(i);
            }
        }
    }

    /// <summary>Writes the generated elements as a document.</summary>
    /// <param name="nodes">The generated elements.</param>
    /// <param name="languageNamespace">The XAML language namespace to declare.</param>
    /// <param name="rootAttributes">Extra attributes for the root.</param>
    /// <returns>The document.</returns>
    private static string Document((int Tag, int ParentSeed, int NameKind, int Modifier)[] nodes, string languageNamespace, string rootAttributes)
    {
        var parents = Parents(nodes);
        var builder = new StringBuilder($"<Page xmlns:x=\"{languageNamespace}\" x:Class=\"App.P\" {rootAttributes}>");
        Write(-1);
        return builder.Append("</Page>").ToString();

        void Write(int index)
        {
            for (var i = 0; i < nodes.Length; i++)
            {
                if (parents[i] != index)
                {
                    continue;
                }

                var (xName, plain, generic) = NameParts(nodes[i].NameKind);
                var tag = Tags[nodes[i].Tag];
                _ = builder.Append('<').Append(tag);
                if (xName is not null)
                {
                    _ = builder.Append($" x:Name=\"{xName}\"");
                }

                if (plain is not null)
                {
                    _ = builder.Append($" Name=\"{plain}\"");
                }

                if (generic)
                {
                    _ = builder.Append(" x:TypeArguments=\"x:String\"");
                }

                _ = builder.Append($" x:FieldModifier=\"{ModifierModel[nodes[i].Modifier].Spelling}\">");
                Write(i);
                _ = builder.Append("</").Append(tag).Append('>');
            }
        }
    }

    /// <summary>Chooses each element's parent from the elements before it, or the root.</summary>
    /// <param name="nodes">The generated elements.</param>
    /// <returns>The parent index of each element, with -1 for the root.</returns>
    private static int[] Parents((int Tag, int ParentSeed, int NameKind, int Modifier)[] nodes)
    {
        var parents = new int[nodes.Length];
        for (var i = 0; i < parents.Length; i++)
        {
            parents[i] = (int)((uint)nodes[i].ParentSeed % (uint)(i + 1)) - 1;
        }

        return parents;
    }

    /// <summary>Describes one way of naming an element.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The <c>x:Name</c> value, the <c>Name</c> value and whether the element names type arguments.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static (string? XName, string? Plain, bool Generic) NameParts(int kind) => NameShapes[kind];
}
