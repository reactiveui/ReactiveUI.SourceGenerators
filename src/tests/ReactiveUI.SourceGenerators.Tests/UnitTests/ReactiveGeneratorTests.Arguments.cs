// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using StringBuilder = System.Text.StringBuilder;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Checks how attribute arguments and declarations the generator cannot use in full shape its output.</summary>
public partial class ReactiveGeneratorTests
{
    /// <summary>
    /// Arguments that name no other property, whether blank, unbound, of the wrong type or named settings, add no
    /// notification, and each field still gets its property.
    /// </summary>
    /// <returns>A task to monitor the async.</returns>
    [Test]
    public async Task AlsoNotifyArgumentsThatNameNoPropertyAreIgnored()
    {
        const string source = """
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;

            namespace TestNs;

            public partial class ViewModel : ReactiveObject
            {
                [Reactive("")]
                private string _blank = string.Empty;

                [Reactive(Undefined)]
                private string _unbound = string.Empty;

                [Reactive(1)]
                private string _number = string.Empty;

                [Reactive(SetModifier = AccessModifier.Protected)]
                private string _setting = string.Empty;
            }
            """;

        var generated = Generate(source, DocumentationMode.Parse);

        await Assert.That(generated).Contains("public string Blank");
        await Assert.That(generated).Contains("public string Unbound");
        await Assert.That(generated).Contains("public string Number");
        await Assert.That(generated).Contains("public string Setting");
        await Assert.That(generated).DoesNotContain("this.RaisePropertyChanged(");
    }

    /// <summary>A partial property's documentation is copied line for line, and only when the build parses it.</summary>
    /// <param name="mode">How the build treats documentation comments.</param>
    /// <param name="copied">Whether the documentation is copied.</param>
    /// <returns>A task to monitor the async.</returns>
    [Test]
    [Arguments(DocumentationMode.Parse, true)]
    [Arguments(DocumentationMode.None, false)]
    public async Task PartialPropertyDocumentationIsCopiedWhenParsed(DocumentationMode mode, bool copied)
    {
        const string source = """
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;

            namespace TestNs;

            public partial class ViewModel : ReactiveObject
            {
                /// <summary>
                /// The first line.
                /// The second line.
                /// </summary>
                [Reactive]
                public required partial string Name { get; set; }
            }
            """;

        var generated = Generate(source, mode);

        await Assert.That(generated).Contains("public required partial string Name");
        await Assert.That(generated.Contains("/// The second line.", StringComparison.Ordinal)).IsEqualTo(copied);
    }

    /// <summary>A partial property with two getters and no setter still generates, with a plain setter.</summary>
    /// <returns>A task to monitor the async.</returns>
    [Test]
    public async Task PartialPropertyWithoutSetterGeneratesAPlainSetter()
    {
        const string source = """
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;

            namespace TestNs;

            public partial class ViewModel : ReactiveObject
            {
                [Reactive]
                public partial string Name { get; get; }
            }
            """;

        var generated = Generate(source, DocumentationMode.Parse);

        await Assert.That(generated).Contains("public partial string Name");
    }

    /// <summary>Runs the reactive generator and joins every file it writes.</summary>
    /// <param name="source">The consumer's source.</param>
    /// <param name="mode">How the build treats documentation comments.</param>
    /// <returns>The generated text.</returns>
    private static string Generate(string source, DocumentationMode mode)
    {
        var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp13).WithDocumentationMode(mode);
        var compilation = CSharpCompilation.Create(
            "TestProject",
            [CSharpSyntaxTree.ParseText(source, parseOptions)],
            TestCompilationReferences.CreateDefault(),
            new(OutputKind.DynamicallyLinkedLibrary));
        var result = CSharpGeneratorDriver.Create(new ReactiveGenerator())
            .WithUpdatedParseOptions(parseOptions)
            .RunGenerators(compilation)
            .GetRunResult()
            .Results[0];

        var text = new StringBuilder();
        foreach (var generated in result.GeneratedSources)
        {
            _ = text.Append(generated.SourceText);
        }

        return result.Exception is null ? text.ToString() : throw result.Exception;
    }
}
