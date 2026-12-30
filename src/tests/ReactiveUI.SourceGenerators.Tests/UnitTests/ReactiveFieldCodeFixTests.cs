// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis.CodeActions;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Exercises the analyzer and fixes with real, regenerated properties in a workspace.</summary>
public sealed class ReactiveFieldCodeFixTests
{
    /// <summary>The diagnostic for writes that skip a setter.</summary>
    private const string WriteId = "RXUISG0027";

    /// <summary>The declaration action for a private field.</summary>
    private const string DeclarationId = "RXUISG0028";

    /// <summary>Only assignments to reactive fields report a warning, including tuple elements and qualified writes.</summary>
    /// <param name="ct">Cancels analysis.</param>
    /// <returns>The diagnostic assertions.</returns>
    [Test]
    public async Task ChecksWriteTargetsOnly(CancellationToken ct)
    {
        const string count = "_count";
        const string source = """
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;
            using Alias = ReactiveUI.SourceGenerators.ReactiveAttribute;
            public partial class Model : ReactiveObject
            {
                [Alias] private int _count;
                [Reactive] private string? _text;
                [Reactive] public int _total;
                [Reactive] private readonly int _limit;
                [Reactive] private static int _static;
                [Reactive] private volatile int _atomic;
                [System.Obsolete] private int _ordinary;
                public void Update(Model other)
                {
                    _count = _ordinary;
                    _ordinary = this._count;
                    _count++;
                    --other._count;
                    _text ??= "updated";
                    (_total, _ordinary) = (1, _count);
                    other._total += _count;
                    _static = 1;
                    var value = _text;
                    Count = 42;
                }
            }
            """;
        using var workspace = new AdhocWorkspace();
        var document = CreateDocument(workspace, source, LanguageVersion.CSharp13);
        var diagnostics = await AnalyzeAsync(document, ct);
        var writes = diagnostics.Where(static d => d.Id == WriteId).ToArray();
        await Assert.That(writes.Select(static d => source[d.Location.SourceSpan.Start..d.Location.SourceSpan.End]))
            .IsEquivalentTo([count, count, count, "_text", "_total", "_total"]);
        await Assert.That(Array.TrueForAll(writes, static d => d.Severity == DiagnosticSeverity.Warning)).IsTrue();
        await Assert.That(diagnostics.Where(static d => d.Id == DeclarationId).Select(static d => source[d.Location.SourceSpan.Start..d.Location.SourceSpan.End]))
            .IsEquivalentTo([count, "_text"]);
    }

    /// <summary>Changing just the assigned name preserves the receiver and operator and avoids local shadowing.</summary>
    /// <param name="write">A write in user code.</param>
    /// <param name="replacement">The property write to expect.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The fixed source assertions.</returns>
    [Test]
    [Arguments("_count = Count;", "this.Count = Count;")]
    [Arguments("this._count += Count;", "this.Count += Count;")]
    [Arguments("other._count++;", "other.Count++;")]
    [Arguments("var value = new Model { _count = 3 };", "var value = new Model { Count = 3 };")]
    public async Task FixesWritesOnOlderCompilers(string write, string replacement, CancellationToken ct)
    {
        var source = $$"""
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;
            public partial class Model : ReactiveObject
            {
                [Reactive] private int _count;
                public void Update(Model other, int Count) { {{write}} }
            }
            """;
        using var workspace = new AdhocWorkspace();
        var document = CreateDocument(workspace, source, LanguageVersion.CSharp12);
        var diagnostic = (await AnalyzeAsync(document, ct)).Single();
        await Assert.That(diagnostic.Id).IsEqualTo(WriteId);
        var updated = await ApplyAsync(document, diagnostic, ct);
        await Assert.That((await updated.GetTextAsync(ct)).ToString()).Contains(replacement);
        await Assert.That(await AnalyzeAsync(updated, ct)).IsEmpty();
        await CompilesAsync(updated, ct);
    }

    /// <summary>Preserves property annotations, setter visibility, inheritance and an initializer using C# field storage.</summary>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The updated declaration assertions.</returns>
    [Test]
    public async Task ConvertsInitializedFieldWithForwardedAttributes(CancellationToken ct)
    {
        const string source = """
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;
            using System.Text.Json.Serialization;
            using System.Runtime.Serialization;
            public partial class Model : ReactiveObject
            {
                // Displayed in the header.
                [Reactive(nameof(Caption), SetModifier = AccessModifier.Private, Inheritance = InheritanceModifier.Virtual)]
                [property: DataMember]
                [JsonPropertyName("display_name")]
                private string _name = "Mary";
                public string Caption => Name;
            }
            """;
        using var workspace = new AdhocWorkspace();
        var document = CreateDocument(workspace, source, LanguageVersion.Preview);
        var diagnostic = (await AnalyzeAsync(document, ct)).Single();
        await Assert.That(diagnostic.Severity).IsEqualTo(DiagnosticSeverity.Hidden);
        var updated = await ApplyAsync(document, diagnostic, ct);
        var text = (await updated.GetTextAsync(ct)).ToString();
        await Assert.That(text).Contains("public virtual partial string Name");
        await Assert.That(text).Contains("private set;");
        await Assert.That(text).Contains("= \"Mary\";");
        await Assert.That(text).Contains("// Displayed in the header.");
        await Assert.That(text).Contains("[JsonPropertyName(\"display_name\")]");
        await Assert.That(text).Contains("[DataMember]");
        await Assert.That(text).DoesNotContain("private string _name");
        await CompilesAsync(updated, ct);
    }

    /// <summary>C# 13 can convert an uninitialized field and uses a generated backing field.</summary>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The updated declaration assertions.</returns>
    [Test]
    public async Task PreservesRequiredAndInit(CancellationToken ct)
    {
        const string source = """
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;
            public partial class Model : ReactiveObject
            {
                [Reactive(UseRequired = true, SetModifier = AccessModifier.Init)] private int m_count;
            }
            """;
        using var workspace = new AdhocWorkspace();
        var document = CreateDocument(workspace, source, LanguageVersion.CSharp13);
        var updated = await ApplyAsync(document, (await AnalyzeAsync(document, ct)).Single(), ct);
        var text = (await updated.GetTextAsync(ct)).ToString();
        await Assert.That(text).Contains("public required partial int Count");
        await Assert.That(text).Contains("init;");
        await CompilesAsync(updated, ct);
    }

    /// <summary>Conversion requires the original storage to be removable without changing user code.</summary>
    /// <param name="declaration">The field and optional uses.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The code action assertions.</returns>
    [Test]
    [Arguments("[Reactive] private int _count = 1;")]
    [Arguments("[Reactive] private int _count, _size;")]
    [Arguments("[Reactive, System.NonSerialized] private int _count;")]
    [Arguments("[Reactive] private int _count; void Bump() => System.Threading.Interlocked.Increment(ref _count);")]
    [Arguments("[Reactive] private int _count; void Read() => int.TryParse(\"1\", out _count);")]
    [Arguments("[Reactive] private int _count; int Read() => _count;")]
    [Arguments("[Reactive] private int m_count; private int _count;")]
    public async Task DeclinesUnsafeConversion(string declaration, CancellationToken ct)
    {
        var source = $$"""
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;
            public partial class Model : ReactiveObject
            {
                {{declaration}}
            }
            """;
        using var workspace = new AdhocWorkspace();
        var document = CreateDocument(workspace, source, LanguageVersion.CSharp13);
        var diagnostic = (await AnalyzeAsync(document, ct)).First(static d => d.Id == DeclarationId);
        await Assert.That(await ActionsAsync(document, diagnostic, ct)).IsEmpty();
    }

    /// <summary>A similarly named attribute from another project does not mark reactive storage.</summary>
    /// <param name="ct">Cancels analysis.</param>
    /// <returns>The diagnostic assertions.</returns>
    [Test]
    public async Task IgnoresUnrelatedAttributes(CancellationToken ct)
    {
        const string source = """
            public class ReactiveAttribute : System.Attribute { }
            public class Other
            {
                [Reactive] private int _count;
                public void Increment() => _count++;
            }
            """;
        var tree = CSharpSyntaxTree.ParseText(source, cancellationToken: ct);
        var compilation = CSharpCompilation.Create("Other", [tree], [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)]);
        var diagnostics = await compilation.WithAnalyzers([new ReactiveFieldAnalyzer()]).GetAnalyzerDiagnosticsAsync(ct);
        await Assert.That(diagnostics).IsEmpty();
    }

    /// <summary>Kept attributes on an external field have no generated source declaration to inspect.</summary>
    /// <param name="ct">Cancels compilation and analysis.</param>
    /// <returns>The diagnostic and code action assertions.</returns>
    [Test]
    public async Task ChecksReferencedFieldWithoutSource(CancellationToken ct)
    {
        const string library = """
            #define REACTIVEUI_SOURCEGENERATORS_KEEP_ATTRIBUTES
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;
            public partial class Model : ReactiveObject
            {
                [Reactive] public int _count;
            }
            """;
        const string source = "public class Editor { public void Update(Model model) => model._count++; }";
        using var workspace = new AdhocWorkspace();
        var project = CreateDocument(workspace, library, LanguageVersion.CSharp13).Project.WithAssemblyName("ProfileModels");
        var compilation = (await project.GetCompilationAsync(ct))!;
        await using var image = new MemoryStream();
        var result = compilation.Emit(image, cancellationToken: ct);
        await Assert.That(result.Success).IsTrue();

        var editor = CreateDocument(workspace, source, LanguageVersion.CSharp13);
        var document = editor.Project.AddMetadataReference(MetadataReference.CreateFromImage(image.ToArray())).GetDocument(editor.Id)!;
        var diagnostic = (await AnalyzeAsync(document, ct)).Single();
        await Assert.That(diagnostic.Id).IsEqualTo(WriteId);
        await Assert.That(await ActionsAsync(document, diagnostic, ct)).IsEmpty();
    }

    /// <summary>Writes with no callable setter are diagnosed without suggesting uncompilable code.</summary>
    /// <param name="modifier">The inaccessible setter.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The code action assertions.</returns>
    [Test]
    [Arguments("Private")]
    [Arguments("Init")]
    public async Task DoesNotAssignThroughInaccessibleSetter(string modifier, CancellationToken ct)
    {
        var source = $$"""
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;
            public partial class Model : ReactiveObject
            {
                [Reactive(SetModifier = AccessModifier.{{modifier}})] public int _count;
            }
            public class External
            {
                public void Set(Model model) => model._count = 1;
            }
            """;
        using var workspace = new AdhocWorkspace();
        var document = CreateDocument(workspace, source, LanguageVersion.CSharp13);
        var diagnostic = (await AnalyzeAsync(document, ct)).Single();
        await Assert.That(diagnostic.Id).IsEqualTo(WriteId);
        await Assert.That(await ActionsAsync(document, diagnostic, ct)).IsEmpty();
    }

    /// <summary>A reference in a second declaration also prevents removing the original field.</summary>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The code action assertions.</returns>
    [Test]
    public async Task ChecksReferencesInOtherPartialFiles(CancellationToken ct)
    {
        const string source = """
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;
            public partial class Model : ReactiveObject
            {
                [Reactive] private int _count;
            }
            """;
        using var workspace = new AdhocWorkspace();
        var first = CreateDocument(workspace, source, LanguageVersion.CSharp13);
        var other = first.Project.AddDocument("Other.cs", "public partial class Model { public ref int Counter => ref _count; }");
        var document = other.Project.GetDocument(first.Id)!;
        var diagnostic = (await AnalyzeAsync(document, ct)).Single();
        await Assert.That(await ActionsAsync(document, diagnostic, ct)).IsEmpty();
    }

    /// <summary>Creates a consumer project with the attribute generator running inside the workspace.</summary>
    /// <param name="workspace">The test workspace.</param>
    /// <param name="source">The declaration to analyze.</param>
    /// <param name="language">The consumer language version.</param>
    /// <returns>The input document.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Document CreateDocument(AdhocWorkspace workspace, string source, LanguageVersion language) =>
        workspace.CurrentSolution.AddProject("Profile", "Profile", LanguageNames.CSharp)
            .WithParseOptions(CSharpParseOptions.Default.WithLanguageVersion(language))
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            .WithMetadataReferences(TestCompilationReferences.CreatePortableDefault())
            .AddMetadataReference(MetadataReference.CreateFromFile(typeof(System.Text.Json.Serialization.JsonPropertyNameAttribute).Assembly.Location))
            .AddMetadataReference(MetadataReference.CreateFromFile(typeof(System.Runtime.Serialization.DataMemberAttribute).Assembly.Location))
            .AddAnalyzerReference(new ReactiveGeneratorReference())
            .AddDocument("Profile.cs", source);

    /// <summary>Runs the analyzer on the generated compilation.</summary>
    /// <param name="document">The input document.</param>
    /// <param name="ct">Cancels analysis.</param>
    /// <returns>The analyzer diagnostics.</returns>
    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(Document document, CancellationToken ct)
    {
        var compilation = (await document.Project.GetCompilationAsync(ct))!;
        return await compilation.WithAnalyzers([new ReactiveFieldAnalyzer()]).GetAnalyzerDiagnosticsAsync(ct);
    }

    /// <summary>Registers the code actions for one diagnostic.</summary>
    /// <param name="document">The input document.</param>
    /// <param name="diagnostic">The location to fix.</param>
    /// <param name="ct">Cancels registration.</param>
    /// <returns>The offered actions.</returns>
    private static async Task<List<CodeAction>> ActionsAsync(Document document, Diagnostic diagnostic, CancellationToken ct)
    {
        var actions = new List<CodeAction>();
        var provider = new ReactiveFieldCodeFixProvider();
        await Assert.That(provider.FixableDiagnosticIds).Contains(diagnostic.Id);
        await Assert.That(provider.GetFixAllProvider()).IsNotNull();
        await provider.RegisterCodeFixesAsync(new(document, diagnostic, (action, _) => actions.Add(action), ct));
        return actions;
    }

    /// <summary>Applies the sole offered code action.</summary>
    /// <param name="document">The input document.</param>
    /// <param name="diagnostic">The diagnostic to fix.</param>
    /// <param name="ct">Cancels application.</param>
    /// <returns>The changed document.</returns>
    private static async Task<Document> ApplyAsync(Document document, Diagnostic diagnostic, CancellationToken ct)
    {
        var action = (await ActionsAsync(document, diagnostic, ct)).Single();
        var operations = await action.GetOperationsAsync(ct);
        return operations.OfType<ApplyChangesOperation>().Single().ChangedSolution.GetDocument(document.Id)!;
    }

    /// <summary>Verifies that regeneration after the edit produces a working declaration.</summary>
    /// <param name="document">The changed document.</param>
    /// <param name="ct">Cancels compilation.</param>
    /// <returns>The assertion task.</returns>
    private static async Task CompilesAsync(Document document, CancellationToken ct)
    {
        var compilation = (await document.Project.GetCompilationAsync(ct))!;
        var errors = compilation.GetDiagnostics(ct).Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();
        await Assert.That(errors).IsEmpty();
    }

    /// <summary>Supplies the generator directly without loading a second copy of the compiler.</summary>
    private sealed class ReactiveGeneratorReference : AnalyzerReference
    {
        /// <summary>The workspace keys the driver state by generator instance.</summary>
        private readonly ImmutableArray<ISourceGenerator> _generators = [new ReactiveGenerator().AsSourceGenerator()];

        /// <inheritdoc/>
        public override string? FullPath => null;

        /// <inheritdoc/>
        public override object Id => typeof(ReactiveGenerator);

        /// <inheritdoc/>
        public override ImmutableArray<DiagnosticAnalyzer> GetAnalyzersForAllLanguages() => [];

        /// <inheritdoc/>
        public override ImmutableArray<DiagnosticAnalyzer> GetAnalyzers(string language) => [];

        /// <inheritdoc/>
        public override ImmutableArray<ISourceGenerator> GetGenerators(string language) => _generators;
    }
}
