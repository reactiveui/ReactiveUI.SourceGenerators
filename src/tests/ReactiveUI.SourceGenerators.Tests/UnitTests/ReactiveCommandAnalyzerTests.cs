// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Unit tests for <see cref="ReactiveCommandAnalyzer" />.</summary>
public sealed class ReactiveCommandAnalyzerTests
{
    /// <summary>A method signature the generator cannot use.</summary>
    private const string InvalidSignatureId = "RXUISG0002";

    /// <summary>An async void command method.</summary>
    private const string AsyncVoidId = "RXUISG0008";

    /// <summary>A scheduler that does not resolve.</summary>
    private const string UnresolvedSchedulerId = "RXUISG0021";

    /// <summary>A condition the command cannot observe.</summary>
    private const string InvalidConditionId = "RXUISG0024";

    /// <summary>A command whose name would conflict with another declaration.</summary>
    private const string NameCollisionId = "RXUISG0025";

    /// <summary>Commands covering every rule, each reported at the text it names.</summary>
    private const string Source = """
        using System.Threading;
        using System.Threading.Tasks;
        using ReactiveUI;
        using ReactiveUI.Primitives.Concurrency;
        using ReactiveUI.SourceGenerators;

        namespace Analyzed;

        public partial class ViewModel : ReactiveObject
        {
            private readonly ISequencer _sequencer = null!;

            private object NotAScheduler => null!;

            [ReactiveCommand]
            private void TwoParameters(int first, int second) { }

            [ReactiveCommand]
            private Task<int> ParameterAndToken(int value, CancellationToken token) => Task.FromResult(value);

            [ReactiveCommand]
            private Task TwoParametersAndToken(int first, int second, CancellationToken token) => Task.CompletedTask;

            [ReactiveCommand]
            private async void FireAndForget() => await Task.Yield();

            [ReactiveCommand]
            private async Task Awaited() => await Task.Yield();

            [ReactiveCommand(OutputScheduler = "RxSchedulers.MainThreadScheduler", BackgroundScheduler = "RxSchedulers.TaskpoolScheduler")]
            private void ShortNames() { }

            [ReactiveCommand(OutputScheduler = nameof(_sequencer))]
            private void Member() { }

            [ReactiveCommand(OutputScheduler = "Missing")]
            private void MissingScheduler() { }

            [ReactiveCommand(BackgroundScheduler = nameof(NotAScheduler))]
            private void WrongType() { }

            private readonly Holder _holder = new();

            [ReactiveCommand(OutputScheduler = "_holder.Sequencer")]
            private void AnotherObjectsMember() { }

            [ReactiveCommand(OutputScheduler = "not (valid")]
            private void Unparsable() { }

            [ReactiveCommand(OutputScheduler = "RxSchedulers")]
            private void TypeName() { }

            private ISequencer WriteOnly { set { } }

            private ISequencer WithParameter(int value) => _sequencer;

            private void NoResult() { }

            private ISequencer Exposed => _sequencer;

            [ReactiveCommand(OutputScheduler = nameof(WriteOnly))]
            private void WriteOnlyScheduler() { }

            [ReactiveCommand(OutputScheduler = nameof(WithParameter))]
            private void ParameterScheduler() { }

            [ReactiveCommand(OutputScheduler = "NoResult()")]
            private void VoidScheduler() { }

            [ReactiveCommand(OutputScheduler = "get_Exposed")]
            private void AccessorScheduler() { }

            private readonly System.Func<ISequencer> _factory = null!;

            [ReactiveCommand(OutputScheduler = "_factory.Invoke()")]
            private void DelegateScheduler() { }

            private ISequencer MakeSequencer() => _sequencer;

            [ReactiveCommand(OutputScheduler = "MakeSequencer()")]
            private void MethodScheduler() { }

            [System.Obsolete]
            private void NotACommand() { }
        }

        public sealed class Holder
        {
            public ISequencer Sequencer => null!;
        }
        """;

    /// <summary>Invalid conditions, names and token positions are reported at their source declarations.</summary>
    /// <returns>The diagnostic assertions.</returns>
    [Test]
    public async Task ReportsUnusableCommandsAtTheirDeclarations()
    {
        const string source = """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;

            public partial class Editor : ReactiveObject
            {
                private int Wrong => 0;
                private IObservable<bool>[] Many => null!;
                private IObservable<bool> Guard(string input) => null!;
                private IObservable<bool> Guard(int count) => null!;
                private IObservable<bool> Check(int count) => null!;
                private IObservable<bool> Check() => null!;
                private ReactiveProperty<bool> Ready { get; } = new(false);
                [NonSerialized] private bool _canPublish;
                [ReactiveCommand(CanExecute = nameof(Wrong))] private void Invalid() { }
                [ReactiveCommand(CanExecute = nameof(Many))] private void InvalidArray() { }
                [ReactiveCommand(CanExecute = nameof(Guard))] private void Overloaded() { }
                [ReactiveCommand(CanExecute = nameof(Check))] private void Checked() { }
                [ReactiveCommand(CanExecute = "Absent")] private void Missing() { }
                [ReactiveCommand(CanExecute = "CanPublish")] private void MissingReactiveAttribute() { }
                [ReactiveCommand(CanExecute = nameof(Ready))] private void Valid() { }
                [ReactiveCommand] private Task Read(CancellationToken first, string path) => Task.CompletedTask;
                [ReactiveCommand] private Task Run(CancellationToken first, CancellationToken last) => Task.CompletedTask;
                [ReactiveCommand] private void Stop(CancellationToken token) { }
                [ReactiveCommand] private void Save() { }
                [ReactiveCommand] private void Close() { }
                private string _closeCommand;
                [ReactiveCommand(Name = "not a name")] private void Rename() { }
            }
            public partial class Editor
            {
                [ReactiveCommand] private Task SaveAsync() => Task.CompletedTask;
            }
            """;
        var references = TestCompilationReferences.CreateDefault();
        await Assert.That(await GetReported(InvalidConditionId, source, references)).IsEquivalentTo(
            ["nameof(Wrong)", "nameof(Many)", "nameof(Guard)", "\"Absent\"", "\"CanPublish\""]);
        await Assert.That(await GetReported(NameCollisionId, source, references)).IsEquivalentTo(["Save", "SaveAsync", "Close"]);
        await Assert.That(await GetReported("RXUISG0026", source, references)).IsEquivalentTo(["\"not a name\""]);
        await Assert.That(await GetReported(InvalidSignatureId, source, references)).IsEquivalentTo(["Read", "Run", "Stop"]);
    }

    /// <summary>Only attributes in the exact package namespace identify command methods.</summary>
    /// <returns>The reported method names.</returns>
    [Test]
    public async Task RecognisesAliasesAndIgnoresLookalikes()
    {
        const string source = """
            using Command = ReactiveUI.SourceGenerators.ReactiveCommandAttribute;
            namespace Other { public class ReactiveCommandAttribute : System.Attribute { } }
            namespace Other.SourceGenerators { public class ReactiveCommandAttribute : System.Attribute { } }
            namespace Other.ReactiveUI.SourceGenerators { public class ReactiveCommandAttribute : System.Attribute { } }
            public class Container
            {
                public class ReactiveCommandAttribute : System.Attribute { }
            }
            public partial class Editor
            {
                [Command] private void Save(int first, int second) { }
                [Container.ReactiveCommand] private void Nested(int first, int second) { }
                [Other.ReactiveCommand] private void Unrelated(int first, int second) { }
                [Other.SourceGenerators.ReactiveCommand] private void DifferentRoot(int first, int second) { }
                [Other.ReactiveUI.SourceGenerators.ReactiveCommand] private void DifferentNamespace(int first, int second) { }
            }
            """;
        await Assert.That(await GetReported(InvalidSignatureId, source, TestCompilationReferences.CreatePortableDefault())).IsEquivalentTo(["Save"]);
    }

    /// <summary>Groups duplicate names across files and points to both declarations without emitting conflicting members.</summary>
    /// <param name="ct">Cancels generation and analysis.</param>
    /// <returns>The compilation, diagnostic and snapshot assertions.</returns>
    [Test]
    public async Task CollisionsAcrossPartialFiles(CancellationToken ct)
    {
        const string first = """
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;
            public partial class RunCommand : ReactiveObject
            {
                [ReactiveCommand] private void Run() { }
                [ReactiveCommand] private void Save() { }
                [ReactiveCommand] private void Delete() { }
                [ReactiveCommand] private void Close() { }
                [ReactiveCommand(Name = "Display")] private void First() { }
                [ReactiveCommand(Name = "Keep")] private void KeepMethod() { }
            }
            public partial class Options : ReactiveObject
            {
                [ReactiveCommand(Name = "Apply")] private void Store() { }
                [ReactiveCommand(Name = "apply")] private void Lower() { }
                [ReactiveCommand(Name = "Reset")] private void Clear() { }
                [ReactiveCommand(Name = "_reset")] private void Rollback() { }
                [ReactiveCommand(Name = "Reload", AwaitValueTask = false)] private void Load() { }
            }
            public partial class _resetCommand : ReactiveObject
            {
                [ReactiveCommand] private void Reset() { }
            }
            """;
        const string second = """
            using ReactiveUI.SourceGenerators;
            using System.Threading.Tasks;
            public partial class RunCommand
            {
                private int _deleteCommand;
                public string CloseCommand => "busy";
                [ReactiveCommand] private Task SaveAsync() => Task.CompletedTask;
                [ReactiveCommand] private void m_save(int input) { }
                [ReactiveCommand(Name = "Display")] private void Second() { }
                [ReactiveCommand] private void Save(string value) { }
            }
            """;
        var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp13);
        var compilation = CSharpCompilation.Create(
            "Collisions",
            [CSharpSyntaxTree.ParseText(first, options, "First.cs", cancellationToken: ct), CSharpSyntaxTree.ParseText(second, options, "Second.cs", cancellationToken: ct)],
            TestCompilationReferences.CreatePortableDefault(),
            new(OutputKind.DynamicallyLinkedLibrary));
        var driver = CSharpGeneratorDriver.Create([new ReactiveCommandGenerator().AsSourceGenerator()], parseOptions: options)
            .RunGeneratorsAndUpdateCompilation(compilation, out var generated, out var errors, ct);
        await Assert.That(errors).IsEmpty();
        await Assert.That(generated.GetDiagnostics(ct).Where(static d => d.Severity == DiagnosticSeverity.Error)).IsEmpty();
        var diagnostics = await generated.WithAnalyzers([new ReactiveCommandAnalyzer()]).GetAnalyzerDiagnosticsAsync(ct);
        await Assert.That(diagnostics.Select(static d => d.Id).Distinct()).IsEquivalentTo([NameCollisionId]);
        await Assert.That(await ConflictingMethodsAsync(diagnostics, ct)).IsEquivalentTo(
            ["Run", "Save", "SaveAsync", "m_save", "Save", "Delete", "Close", "First", "Second", "Store", "Lower", "Clear", "Rollback", "Reset"]);
        await GeneratorSnapshot.VerifyAsync(driver, "REACTIVECMD", nameof(ReactiveCommandAnalyzerTests), nameof(CollisionsAcrossPartialFiles));
    }

    /// <summary>Checks callable method shapes, inherited members and static conditions against the command API.</summary>
    /// <returns>The diagnostic assertions.</returns>
    [Test]
    public async Task ConditionsRequireAccessibleReadableMembers()
    {
        const string source = """
            using System;
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;
            public class Base : ReactiveObject
            {
                private IObservable<bool> Hidden => null!;
                protected IObservable<bool> WriteOnly { private get; set; }
                protected IObservable<bool> Inherited => null!;
            }
            public partial class Page : Base
            {
                private static bool Always => true;
                private static IObservable<bool> Global => null!;
                private bool Switch;
                private int NotObservable() => 1;
                private IObservable<bool> Generic<T>() => null!;
                private IObservable<bool> Input(int value) => null!;
                private IObservable<bool> Create() => null!;
                [ReactiveCommand(CanExecute = "Hidden")] private void MissingRead() { }
                [ReactiveCommand(CanExecute = nameof(WriteOnly))] private void MissingGet() { }
                [ReactiveCommand(CanExecute = nameof(Always))] private void NoNotifications() { }
                [ReactiveCommand(CanExecute = nameof(Switch))] private void NoStream() { }
                [ReactiveCommand(CanExecute = nameof(NotObservable))] private void WrongResult() { }
                [ReactiveCommand(CanExecute = nameof(Generic))] private void NeedsTypeArgument() { }
                [ReactiveCommand(CanExecute = nameof(Input))] private void NeedsArgument() { }
                [ReactiveCommand(CanExecute = nameof(Inherited))] private void FromBase() { }
                [ReactiveCommand(CanExecute = nameof(Global))] private void Static() { }
                [ReactiveCommand(CanExecute = nameof(Create))] private void FromFactory() { }
                [ReactiveCommand(CanExecute = "get_Global")] private void FromAccessor() { }
                [ReactiveCommand(UnknownOption = "test")] private void IncompleteAttribute() { }
            }
            """;
        await Assert.That(await GetReported(InvalidConditionId, source, TestCompilationReferences.CreatePortableDefault())).IsEquivalentTo(
            ["\"Hidden\"", "nameof(WriteOnly)", "nameof(Always)", "nameof(Switch)", "nameof(NotObservable)", "nameof(Generic)", "nameof(Input)", "\"get_Global\""]);
    }

    /// <summary>A condition can name a property that a base type's reactive field gains during the same build.</summary>
    /// <param name="ct">Cancels generation and analysis.</param>
    /// <returns>The compilation and diagnostic assertions.</returns>
    [Test]
    public async Task ConditionsFollowReactiveFieldsInBaseTypes(CancellationToken ct)
    {
        const string source = """
            using System;
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;
            public partial class Base : ReactiveObject
            {
                [Reactive] private IObservable<bool> _ready;
                [Reactive] private bool _reviewed;
            }
            public partial class Page : Base
            {
                [ReactiveCommand(CanExecute = nameof(Ready))] private void Send() { }
                [ReactiveCommand(CanExecute = nameof(Reviewed))] private void Publish() { }
                public object[] Commands() => new object[] { SendCommand, PublishCommand };
            }
            """;
        var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp13);
        var compilation = CSharpCompilation.Create(
            "BaseConditions",
            [CSharpSyntaxTree.ParseText(source, options, cancellationToken: ct)],
            TestCompilationReferences.CreateDefault(),
            new(OutputKind.DynamicallyLinkedLibrary));
        _ = CSharpGeneratorDriver.Create([new ReactiveCommandGenerator().AsSourceGenerator(), new ReactiveGenerator().AsSourceGenerator()], parseOptions: options)
            .RunGeneratorsAndUpdateCompilation(compilation, out var generated, out _, ct);

        await Assert.That(generated.GetDiagnostics(ct).Where(static d => d.Severity == DiagnosticSeverity.Error)).IsEmpty();
        await Assert.That(await generated.WithAnalyzers([new ReactiveCommandAnalyzer()]).GetAnalyzerDiagnosticsAsync(ct)).IsEmpty();
    }

    /// <summary>Only the properties a referenced assembly actually exposes can guard a command.</summary>
    /// <param name="ct">Cancels compilation and analysis.</param>
    /// <returns>The generated source and invalid condition assertions.</returns>
    [Test]
    public async Task ConditionsUsePublishedPropertiesOfReferencedTypes(CancellationToken ct)
    {
        const string library = """
            #define REACTIVEUI_SOURCEGENERATORS_KEEP_ATTRIBUTES
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;
            public class ReviewBase : ReactiveObject
            {
                [Reactive] protected bool _ready;
                public bool Reviewed => true;
            }
            """;
        const string source = """
            using ReactiveUI.SourceGenerators;
            public partial class Editor : ReviewBase
            {
                [ReactiveCommand(CanExecute = "Ready")] private void Send() { }
                [ReactiveCommand(CanExecute = nameof(Reviewed))] private void Publish() { }
                public object Command => PublishCommand;
            }
            """;
        var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp13);
        var references = TestCompilationReferences.CreateDefault();
        var parent = CSharpCompilation.Create(
            "ReviewModels",
            [CSharpSyntaxTree.ParseText(library, options, cancellationToken: ct)],
            references,
            new(OutputKind.DynamicallyLinkedLibrary));
        await using var image = new MemoryStream();
        await Assert.That(parent.Emit(image, cancellationToken: ct).Success).IsTrue();
        image.Position = 0;
        var child = CSharpCompilation.Create(
            "ReviewPage",
            [CSharpSyntaxTree.ParseText(source, options, cancellationToken: ct)],
            references.Add(MetadataReference.CreateFromStream(image)),
            new(OutputKind.DynamicallyLinkedLibrary));
        var driver = CSharpGeneratorDriver.Create([new ReactiveCommandGenerator().AsSourceGenerator()], parseOptions: options)
            .RunGeneratorsAndUpdateCompilation(child, out var generated, out var errors, ct);
        await Assert.That(errors).IsEmpty();
        await Assert.That(generated.GetDiagnostics(ct).Where(static d => d.Severity == DiagnosticSeverity.Error)).IsEmpty();
        var diagnostics = await generated.WithAnalyzers([new ReactiveCommandAnalyzer()]).GetAnalyzerDiagnosticsAsync(ct);
        await Assert.That(diagnostics.Select(static d => d.Id)).IsEquivalentTo([InvalidConditionId]);
        await Assert.That(diagnostics[0].Location.SourceSpan.Start).IsEqualTo(source.IndexOf("\"Ready\"", StringComparison.Ordinal));
        await GeneratorSnapshot.VerifyAsync(driver, "REACTIVECMD", nameof(ReactiveCommandAnalyzerTests), nameof(ConditionsUsePublishedPropertiesOfReferencedTypes));
    }

    /// <summary>Rejects signatures whose types or passing convention cannot appear on a command property.</summary>
    /// <returns>The diagnostic assertions.</returns>
    [Test]
    public async Task RejectsUnsupportedCommandTypes()
    {
        const string source = """
            using System;
            using ReactiveUI.SourceGenerators;
            public partial class Page<T>
            {
                private int value;
                [ReactiveCommand] private T Accept(T input) => input;
                [ReactiveCommand] private U Pick<U>() => default;
                [ReactiveCommand] private ref int Address() => ref value;
                [ReactiveCommand] private Span<int> Buffer() => default;
                [ReactiveCommand] private void Reset(ref int x) => x = 0;
                [ReactiveCommand] private void Read(ReadOnlySpan<char> text) { }
                [ReactiveCommand(AwaitValueTask = Missing)] private void UnresolvedOption() { }
            }
            """;
        await Assert.That(await GetReported(InvalidSignatureId, source, TestCompilationReferences.CreatePortableDefault())).IsEquivalentTo(
            ["Pick", "Address", "Buffer", "Reset", "Read"]);
    }

    /// <summary>Only a method with more than one parameter besides a CancellationToken is reported.</summary>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task ReportsMethodsWithMoreThanOneCommandParameter()
    {
        var reported = await GetReported(InvalidSignatureId);

        await Assert.That(reported).IsEquivalentTo(["TwoParameters", "TwoParametersAndToken"]);
    }

    /// <summary>Only an async void method is reported; an async Task method is not.</summary>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task ReportsAsyncVoidMethods()
    {
        var reported = await GetReported(AsyncVoidId);

        await Assert.That(reported).IsEquivalentTo(["FireAndForget"]);
    }

    /// <summary>Only schedulers the generator cannot resolve are reported; short names and members are not.</summary>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task ReportsSchedulersThatDoNotResolve()
    {
        var reported = await GetReported(UnresolvedSchedulerId);

        await Assert.That(reported).IsEquivalentTo(
        [
            "\"Missing\"", "nameof(NotAScheduler)", "\"_holder.Sequencer\"", "\"not (valid\"", "\"RxSchedulers\"",
            "nameof(WriteOnly)", "nameof(WithParameter)", "\"NoResult()\"", "\"get_Exposed\"", "\"_factory.Invoke()\"",
        ]);
    }

    /// <summary>Without ReactiveUI's command factories no scheduler can resolve, so every one is reported.</summary>
    /// <param name="reactiveUiStub">Source standing in for ReactiveUI: none, or a command type without factories.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    [Arguments("")]
    [Arguments("namespace ReactiveUI { public static class ReactiveCommand { public static void Create() { } } }")]
    public async Task ReportsSchedulersWithoutReactiveUiCommandFactories(string reactiveUiStub)
    {
        var source = reactiveUiStub + """

            namespace Analyzed
            {
                public partial class ViewModel
                {
                    public static object Anything => null!;

                    [ReactiveUI.SourceGenerators.ReactiveCommand(OutputScheduler = "Anything")]
                    private void Command() { }
                }
            }
            """;
        var references = TestCompilationReferences.CreateForAssemblies(typeof(object).Assembly, typeof(ReactiveCommandAttribute).Assembly);

        var reported = await GetReported(UnresolvedSchedulerId, source, references);

        await Assert.That(reported).IsEquivalentTo(["\"Anything\""]);
    }

    /// <summary>
    /// A scheduler argument whose value is not a string, or does not compile, and a positional argument, are left to
    /// the compiler.
    /// </summary>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task IgnoresSchedulerArgumentsThatAreNotStrings()
    {
        const string source = """
            using ReactiveUI.SourceGenerators;

            public partial class ViewModel
            {
                [ReactiveCommand(OutputScheduler = 42)]
                private void Command() { }

                [ReactiveCommand(OutputScheduler = UndefinedName)]
                private void Unbound() { }

                [ReactiveCommand("Missing")]
                private void Positional() { }
            }
            """;

        var reported = await GetReported(UnresolvedSchedulerId, source, TestCompilationReferences.CreateDefault());

        await Assert.That(reported).IsEmpty();
    }

    /// <summary>The analyzer exposes every command rule.</summary>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task SupportsItsRules()
    {
        var ids = new List<string>();
        foreach (var descriptor in new ReactiveCommandAnalyzer().SupportedDiagnostics)
        {
            ids.Add(descriptor.Id);
        }

        await Assert.That(ids).IsEquivalentTo([InvalidSignatureId, AsyncVoidId, UnresolvedSchedulerId, InvalidConditionId, NameCollisionId, "RXUISG0026"]);
    }

    /// <summary>Checks that the second location identifies the conflicting declaration across files.</summary>
    /// <param name="diagnostics">The collision diagnostics.</param>
    /// <param name="ct">Cancels reading the affected files.</param>
    /// <returns>The methods whose generated names collide.</returns>
    private static async Task<List<string>> ConflictingMethodsAsync(ImmutableArray<Diagnostic> diagnostics, CancellationToken ct)
    {
        var names = new List<string>();
        foreach (var diagnostic in diagnostics)
        {
            var location = diagnostic.Location;
            var text = await location.SourceTree!.GetTextAsync(ct);
            var name = text.ToString(location.SourceSpan);
            names.Add(name);
            await Assert.That(diagnostic.AdditionalLocations).HasSingleItem();
            if (name is "Delete" or "First")
            {
                await Assert.That(diagnostic.AdditionalLocations[0].SourceTree!.FilePath).IsEqualTo("Second.cs");
            }
        }

        return names;
    }

    /// <summary>Analyzes <see cref="Source"/> and gets the text each diagnostic with an ID is reported at.</summary>
    /// <param name="id">The diagnostic ID.</param>
    /// <returns>The source text at each reported location.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task<List<string>> GetReported(string id) => GetReported(id, Source, TestCompilationReferences.CreateDefault());

    /// <summary>Analyzes a source and gets the text each diagnostic with an ID is reported at.</summary>
    /// <param name="id">The diagnostic ID.</param>
    /// <param name="source">The source to analyze.</param>
    /// <param name="references">The compilation's references.</param>
    /// <returns>The source text at each reported location.</returns>
    private static async Task<List<string>> GetReported(string id, string source, ImmutableArray<MetadataReference> references)
    {
        var tree = CSharpSyntaxTree.ParseText(source, CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp13));
        var compilation = CSharpCompilation.Create(
            nameof(ReactiveCommandAnalyzerTests),
            [tree],
            references,
            new(OutputKind.DynamicallyLinkedLibrary));
        var diagnostics = await compilation.WithAnalyzers([new ReactiveCommandAnalyzer()]).GetAnalyzerDiagnosticsAsync();
        var text = await tree.GetTextAsync();

        var reported = new List<string>();
        foreach (var diagnostic in diagnostics)
        {
            if (diagnostic.Id == id)
            {
                reported.Add(text.ToString(diagnostic.Location.SourceSpan));
            }
        }

        return reported;
    }
}
