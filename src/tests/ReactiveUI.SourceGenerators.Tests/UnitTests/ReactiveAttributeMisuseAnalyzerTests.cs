// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Unit tests for <see cref="ReactiveAttributeMisuseAnalyzer" />.</summary>
public sealed class ReactiveAttributeMisuseAnalyzerTests
{
    /// <summary>Identifies the diagnostic validated by this test class.</summary>
    private const string ReactivePartialDiagnosticId = "RXUISG0020";

    /// <summary>Dependencies can name inherited and generated properties, but not methods or inaccessible getters.</summary>
    /// <param name="token">Cancels generation and analysis.</param>
    /// <returns>The asynchronous diagnostic checks.</returns>
    [Test]
    public async Task ChecksDependenciesAfterGeneration(CancellationToken token)
    {
        const string source = """
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;
            public class Parent : ReactiveObject
            {
                public int FromBase => 0;
                public int Hidden { private get; set; }
            }
            public partial class Person : Parent
            {
                [Reactive(nameof(FromBase), nameof(Display), nameof(Refresh), "Missing", "Hidden", nameof(Global), "No.Property", "Broken\"Text")]
                private int _age;
                [Reactive] private string _display = "";
                [Reactive(nameof(Age))] public partial bool Ready { get; set; }
                public static int Global => 0;
                public void Refresh() { }
            }
            """;

        var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp13);
        var tree = CSharpSyntaxTree.ParseText(source, options, cancellationToken: token);
        var compilation = CSharpCompilation.Create(
            "Dependencies",
            [tree],
            TestCompilationReferences.CreatePortableDefault(),
            new(OutputKind.DynamicallyLinkedLibrary));
        _ = CSharpGeneratorDriver.Create([new ReactiveGenerator().AsSourceGenerator()], parseOptions: options)
            .RunGeneratorsAndUpdateCompilation(compilation, out var generated, out _, token);
        await Assert.That(generated.GetDiagnostics(token).Where(static d => d.Severity == DiagnosticSeverity.Error)).IsEmpty();
        var diagnostics = await generated.WithAnalyzers([new ReactiveAttributeMisuseAnalyzer()]).GetAnalyzerDiagnosticsAsync(token);
        var locations = diagnostics.Where(static diagnostic => diagnostic.Id == "RXUISG0023")
            .Select(static diagnostic => source.Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length))
            .ToArray();
        await Assert.That(locations).IsEquivalentTo(["nameof(Refresh)", "\"Missing\"", "\"Hidden\"", "nameof(Global)", "\"No.Property\"", "\"Broken\\\"Text\""]);
    }

    /// <summary>Verifies a non-partial property annotated with <c>[Reactive]</c> produces a warning.</summary>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task WhenReactiveOnNonPartialPropertyThenWarn()
    {
        const string source = """
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;

            namespace TestNs;

            public partial class TestVM : ReactiveObject
            {
                [Reactive]
                public bool IsVisible { get; set; }
            }
            """;

        var diagnostics = await GetDiagnostics(source);

        await AssertContainsDiagnostic(diagnostics, ReactivePartialDiagnosticId);
    }

    /// <summary>Verifies a non-partial containing type annotated with a <c>[Reactive]</c> property produces a warning.</summary>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task WhenReactiveOnNonPartialContainingTypeThenWarn()
    {
        const string source = """
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;

            namespace TestNs;

            public class TestVM : ReactiveObject
            {
                [Reactive]
                public partial bool IsVisible { get; set; }
            }
            """;

        var diagnostics = await GetDiagnostics(source);

        await AssertContainsDiagnostic(diagnostics, ReactivePartialDiagnosticId);
    }

    /// <summary>Verifies no warning is produced when both property and containing type are partial.</summary>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task WhenReactiveOnPartialPropertyAndTypeThenNoWarn()
    {
        const string source = """
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;

            namespace TestNs;

            public partial class TestVM : ReactiveObject
            {
                [Reactive]
                public partial bool IsVisible { get; set; }
            }
            """;

        var diagnostics = await GetDiagnostics(source);

        await AssertDoesNotContainDiagnostic(diagnostics, ReactivePartialDiagnosticId);
    }

    /// <summary>Verifies a property written outside any type, which no generator can reach, still warns.</summary>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task WhenReactiveOnPropertyOutsideATypeThenWarns()
    {
        const string source = """
            namespace TestNs;

            [Reactive]
            public partial bool IsVisible { get; set; }
            """;

        var diagnostics = await GetDiagnostics(source);

        await AssertContainsDiagnostic(diagnostics, ReactivePartialDiagnosticId);
    }

    /// <summary>Verifies the analyzer recognizes the explicit ReactiveAttribute name.</summary>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task WhenReactiveAttributeSuffixUsedThenWarns()
    {
        const string source = """
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;

            namespace TestNs;

            public partial class TestVM : ReactiveObject
            {
                [ReactiveAttribute]
                public bool IsVisible { get; set; }
            }
            """;

        var diagnostics = await GetDiagnostics(source);

        await AssertContainsDiagnostic(diagnostics, ReactivePartialDiagnosticId);
    }

    /// <summary>Verifies unrelated attributes do not trigger the diagnostic.</summary>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task WhenOnlyNonReactiveAttributesExistThenDoesNotWarn()
    {
        const string source = """
            using System;
            using ReactiveUI;

            namespace TestNs;

            public partial class TestVM : ReactiveObject
            {
                [Obsolete]
                public bool IsVisible { get; set; }
            }
            """;

        var diagnostics = await GetDiagnostics(source);

        await AssertDoesNotContainDiagnostic(diagnostics, ReactivePartialDiagnosticId);
    }

    /// <summary>Gets diagnostics produced by the analyzer for the supplied source.</summary>
    /// <param name="source">The source to analyze.</param>
    /// <returns>A task that resolves to the diagnostics.</returns>
    private static async Task<Diagnostic[]> GetDiagnostics(string source)
    {
        var syntaxTree = CSharpSyntaxTree.ParseText(source, CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp13));

        var compilation = CSharpCompilation.Create(
            assemblyName: "AnalyzerTests",
            syntaxTrees: [syntaxTree],
            references: [
                MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
                MetadataReference.CreateFromFile(typeof(Enumerable).Assembly.Location),
            ],
            options: new(OutputKind.DynamicallyLinkedLibrary));

        var analyzer = new ReactiveAttributeMisuseAnalyzer();

        var compilationWithAnalyzers = compilation.WithAnalyzers([analyzer]);
        return (await compilationWithAnalyzers.GetAnalyzerDiagnosticsAsync()).ToArray();
    }

    /// <summary>Asserts that the diagnostics contain the specified ID.</summary>
    /// <param name="diagnostics">The diagnostics to inspect.</param>
    /// <param name="diagnosticId">The expected diagnostic ID.</param>
    /// <returns>A task that represents the assertion.</returns>
    private static async Task AssertContainsDiagnostic(IEnumerable<Diagnostic> diagnostics, string diagnosticId)
    {
        var found = false;
        foreach (var diagnostic in diagnostics)
        {
            if (diagnostic.Id != diagnosticId)
            {
                continue;
            }

            found = true;
            break;
        }

        await Assert.That(found).IsTrue();
    }

    /// <summary>Asserts that the diagnostics do not contain the specified ID.</summary>
    /// <param name="diagnostics">The diagnostics to inspect.</param>
    /// <param name="diagnosticId">The unexpected diagnostic ID.</param>
    /// <returns>A task that represents the assertion.</returns>
    private static async Task AssertDoesNotContainDiagnostic(IEnumerable<Diagnostic> diagnostics, string diagnosticId)
    {
        var found = false;
        foreach (var diagnostic in diagnostics)
        {
            if (diagnostic.Id != diagnosticId)
            {
                continue;
            }

            found = true;
            break;
        }

        await Assert.That(found).IsFalse();
    }
}
