// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

extern alias analyzer;

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using ReactiveUI.Binding.SourceGenerators.Tests.Helpers;

namespace ReactiveUI.Binding.SourceGenerators.Tests;

/// <summary>
/// Covers RXUIBIND021, a binding call with no generated binding. The analyzer runs over the compilation the generators
/// produced, as it does in a build, so a call is reported only when nothing replaced it.
/// </summary>
public class NoGeneratedBindingAnalyzerTests
{
    /// <summary>The diagnostic reported for a call with no generated binding.</summary>
    private const string NoGeneratedBinding = "RXUIBIND021";

    /// <summary>The diagnostic for competing implementations with the same caller key.</summary>
    private const string AmbiguousCaller = "RXUIBIND023";

    /// <summary>The property introduced after binding discovery.</summary>
    private const string GeneratedProperty = "Nickname";

    /// <summary>A view model whose members are all declared in source, and a member another generator adds.</summary>
    private const string Model = """
        using System;
        using System.ComponentModel;
        using System.Linq.Expressions;
        using System.Windows.Input;
        using ReactiveUI.Binding;

        namespace App
        {
            public partial class Person : INotifyPropertyChanged
            {
                public event PropertyChangedEventHandler? PropertyChanged;

                public string? Name { get; set; }
                public string? City { get; set; }

                public ICommand? Save { get; set; }
            }

            public static class Usage
            {
                public static void Run(Person person, Func<Person, string?> stored, ICommand command)
                {
                    CALLS
                }
            }
        }
        """;

    /// <summary>A call the generator binds is replaced, so nothing is reported, with or without interceptors.</summary>
    /// <param name="intercept">Whether the build opts into interceptors.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task GeneratedCall_IsNotReported(bool intercept) =>
        await Assert.That(await AnalyzeAsync(Calls("person.WhenAnyValue(x => x.Name);"), [], intercept, languageVersion: LanguageVersion.CSharp13)).IsEmpty();

    /// <summary>
    /// A call through a member another source generator adds has no generated binding, so it is reported. The caller
    /// cannot make another generator's output visible, so it stays a warning.
    /// </summary>
    /// <param name="intercept">Whether the build opts into interceptors.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task MemberFromAnotherGenerator_IsReported(bool intercept)
    {
        var diagnostics = await AnalyzeAsync(
            Calls("person.WhenAnyValue(x => x.Nickname);"),
            [new NicknameGenerator().AsSourceGenerator()],
            intercept,
            languageVersion: LanguageVersion.CSharp13);

        await Assert.That(diagnostics.Select(static d => d.Id)).IsEquivalentTo([NoGeneratedBinding]);
        await Assert.That(diagnostics[0].GetMessage()).Contains("'WhenAnyValue' has no generated binding");
        await Assert.That(diagnostics[0].Severity).IsEqualTo(DiagnosticSeverity.Warning);
    }

    /// <summary>Another call with the same signature must not hide a selector a sibling generator supplied.</summary>
    /// <param name="version">The language version selecting the dispatch mechanism.</param>
    /// <param name="intercept">Whether to opt into interceptors.</param>
    /// <param name="reverse">Whether the invisible property is called first.</param>
    /// <returns>The diagnostic location and severity assertions.</returns>
    [Test]
    [Arguments(LanguageVersion.CSharp7_3, false, false)]
    [Arguments(LanguageVersion.CSharp7_3, false, true)]
    [Arguments(LanguageVersion.CSharp10, false, false)]
    [Arguments(LanguageVersion.CSharp10, false, true)]
    [Arguments(LanguageVersion.CSharp14, true, false)]
    [Arguments(LanguageVersion.CSharp14, true, true)]
    public async Task ChecksEveryDispatchKey(LanguageVersion version, bool intercept, bool reverse)
    {
        const string Valid = "person.WhenChanged(x => x.City);";
        const string Invisible = "person.WhenChanged(x => x.Nickname);";
        var source = Calls(reverse ? $"{Invisible}\n{Valid}" : $"{Valid}\n{Invisible}");
        var diagnostics = await AnalyzeAsync(source, [new NicknameGenerator().AsSourceGenerator()], intercept, version);
        await Assert.That(diagnostics.Select(static d => d.Id)).IsEquivalentTo([NoGeneratedBinding]);
        await Assert.That(diagnostics[0].Severity).IsEqualTo(DiagnosticSeverity.Warning);
        await Assert.That(source[diagnostics[0].Location.SourceSpan.Start..diagnostics[0].Location.SourceSpan.End]).IsEqualTo(GeneratedProperty);
    }

    /// <summary>Two paths sharing one caller location cannot silently select the first observation.</summary>
    /// <param name="ct">Cancels rewriting the document.</param>
    /// <returns>The diagnostic location assertions.</returns>
    [Test]
    public async Task ReportsBothIndistinguishableCalls(CancellationToken ct)
    {
        const string First = "person.WhenChanged(x => x.Name)";
        const string Second = "person.WhenChanged(x => x.City)";
        var source = Calls($"{First}; {Second};");
        var diagnostics = await AnalyzeAsync(source, [], false, LanguageVersion.CSharp7_3);
        await Assert.That(diagnostics.Select(static d => d.Id)).IsEquivalentTo([AmbiguousCaller, AmbiguousCaller]);
        await Assert.That(diagnostics.Select(d => source[d.Location.SourceSpan.Start..d.Location.SourceSpan.End])).IsEquivalentTo([First, Second]);
        var rewritten = await CodeFixRunner.SplitBindingCallsAsync(source, diagnostics[0], ct);
        await Assert.That(rewritten).IsNotNull();
        await Assert.That(await AnalyzeAsync(rewritten!, [], false, LanguageVersion.CSharp7_3)).IsEmpty();
    }

    /// <summary>Checks the actual mapped path against every segment of a generated legacy condition.</summary>
    /// <returns>The diagnostic assertions.</returns>
    [Test]
    public async Task RecognizesDistinctPathsAtOneMappedLine()
    {
        var source = Calls("""
            #line 67 "Views/Screen.cs"
            person.WhenChanged(x => x.Name);
            #line 67 "Client/Views/Screen.cs"
            person.WhenChanged(x => x.City);
            #line 67 "Server\Views\Screen.cs"
            person.WhenChanged(x => x.Name);
            #line 67 "Mobile/Views\Screen.cs"
            person.WhenChanged(x => x.City);
            #line 67 "Mobile/Views\screen.cs"
            person.WhenChanged(x => x.Name);
            #line 67 "Views/main.cs"
            person.WhenChanged(x => x.City);
            #line default
            """);
        await Assert.That(await AnalyzeAsync(source, [], false, LanguageVersion.CSharp7_3)).IsEmpty();
    }

    /// <summary>Two identical binding statements on one line need one implementation and no diagnostic.</summary>
    /// <returns>The compilation and diagnostic assertions.</returns>
    [Test]
    public async Task RepeatedBindingOnOneLineCompiles()
    {
        const string statement = "person.BindOneWay(person, x => x.Name, y => y.City);";
        var source = Calls($"{statement} {statement} {statement}\n{statement}").Replace("?", string.Empty, StringComparison.Ordinal);
        var result = TestHelper.RunGenerator(source, LanguageVersion.CSharp7_3);
        await result.CompilationSucceeds();
        await Assert.That(await AnalyzeAsync(source, [], false, LanguageVersion.CSharp7_3)).IsEmpty();
    }

    /// <summary>Missing selectors cannot borrow a sibling's branch even on the same legacy caller line.</summary>
    /// <returns>The diagnostic assertions.</returns>
    [Test]
    public async Task MissingMemberBesideSupportedSelector()
    {
        var source = Calls("person.WhenChanged(x => x.City); person.WhenChanged(x => x.Nickname);");
        var diagnostics = await AnalyzeAsync(source, [new NicknameGenerator().AsSourceGenerator()], false, LanguageVersion.CSharp7_3);
        await Assert.That(diagnostics.Select(static d => d.Id)).IsEquivalentTo([NoGeneratedBinding]);
        await Assert.That(source[diagnostics[0].Location.SourceSpan.Start..diagnostics[0].Location.SourceSpan.End]).IsEqualTo(GeneratedProperty);
    }

    /// <summary>An explicit caller path can prevent the generated branch from being reached.</summary>
    /// <param name="path">The expression supplied instead of the compiler's path.</param>
    /// <returns>The diagnostic assertions.</returns>
    [Test]
    [Arguments("null")]
    [Arguments("person.Name")]
    [Arguments("\"another.cs\"")]
    public async Task ExplicitPathDoesNotMatchGeneratedBranch(string path)
    {
        var source = Calls($"#line 42 \"Views/Profile.cs\"\nperson.WhenChanged(x => x.City, callerFilePath: {path});");
        var diagnostics = await AnalyzeAsync(source, [], false, LanguageVersion.CSharp7_3);
        await Assert.That(diagnostics.Select(static d => d.Id)).IsEquivalentTo([NoGeneratedBinding]);
    }

    /// <summary>Each expression in a multi-property caller key has to agree with the selected branch.</summary>
    /// <returns>The diagnostic assertions.</returns>
    [Test]
    public async Task ChecksEachSelectorInAnExpressionKey()
    {
        var source = Calls("""
            person.WhenChanged(x => x.City, x => x.City, x => x.Name);
            person.WhenChanged(x => x.City, x => x.Name, x => x.City);
            person.WhenChanged(x => x.City, x => x.Name, x => x.Nickname);
            """);
        var diagnostics = await AnalyzeAsync(source, [new NicknameGenerator().AsSourceGenerator()], false, LanguageVersion.CSharp10);
        await Assert.That(diagnostics.Select(static d => d.Id)).IsEquivalentTo([NoGeneratedBinding]);
        await Assert.That(source[diagnostics[0].Location.SourceSpan.Start..diagnostics[0].Location.SourceSpan.End]).IsEqualTo(GeneratedProperty);
    }

    /// <summary>Two different bindings with a shared mapped location need two diagnostics.</summary>
    /// <param name="ct">Cancels the code fix.</param>
    /// <returns>The source and diagnostic assertions.</returns>
    [Test]
    public async Task SplitsOnlyBindingStatementsOnTheLastLine(CancellationToken ct)
    {
        const string source = """
            using ReactiveUI.Binding;
            class Person
            {
                public string City { get; set; }
                public string Name { get; set; }
                void Other() { }
                public void Run() { this.BindOneWay(this, x => x.Name, y => y.City); Other(); this.BindOneWay(this, x => x.City, y => y.Name); } }
            """;
        var diagnostics = await AnalyzeAsync(source, [], false, LanguageVersion.CSharp7_3);
        await Assert.That(diagnostics.Select(static d => d.Id)).IsEquivalentTo([AmbiguousCaller, AmbiguousCaller]);
        var rewritten = await CodeFixRunner.SplitBindingCallsAsync(source, diagnostics[0], ct);
        await Assert.That(rewritten!).Contains("; Other();\n    this.BindOneWay");
        await Assert.That(await AnalyzeAsync(rewritten!, [], false, LanguageVersion.CSharp7_3)).IsEmpty();
    }

    /// <summary>An expression-bodied member cannot be fixed by splitting adjacent statements.</summary>
    /// <param name="ct">Cancels the code fix.</param>
    /// <returns>The code action assertions.</returns>
    [Test]
    public async Task LeavesExpressionBodiedCallsIntact(CancellationToken ct)
    {
        const string source = """
            using ReactiveUI.Binding;
            class Person
            {
                public string City { get; set; }
                public string Name { get; set; }
                public object Both() => (this.WhenChanged(x => x.Name), this.WhenChanged(x => x.City));
            }
            """;
        var diagnostics = await AnalyzeAsync(source, [], false, LanguageVersion.CSharp7_3);
        await Assert.That(await CodeFixRunner.SplitBindingCallsAsync(source, diagnostics[0], ct)).IsNull();
    }

    /// <summary>A line split cannot separate calls nested in one expression.</summary>
    /// <param name="ct">Cancels rewriting the document.</param>
    /// <returns>The code action assertions.</returns>
    [Test]
    public async Task LeavesNestedCallsIntact(CancellationToken ct)
    {
        var source = Calls("var pair = (person.WhenChanged(x => x.Name), person.WhenChanged(x => x.City));");
        var diagnostics = await AnalyzeAsync(source, [], false, LanguageVersion.CSharp7_3);
        await Assert.That(await CodeFixRunner.SplitBindingCallsAsync(source, diagnostics[0], ct)).IsNull();
    }

    /// <summary>Identical paths and expression dispatch do not conflict.</summary>
    /// <param name="calls">Two calls on one line.</param>
    /// <param name="version">The consumer language version.</param>
    /// <returns>The diagnostic assertions.</returns>
    [Test]
    [Arguments("person.WhenChanged(x => x.Name); person.WhenChanged(a => a.Name);", LanguageVersion.CSharp7_3)]
    [Arguments("person.WhenChanged(x => x.Name); person.WhenChanged(x => x.City);", LanguageVersion.CSharp10)]
    [Arguments("person.WhenChanged(x => x.Name); person.WhenChanging(x => x.City);", LanguageVersion.CSharp7_3)]
    public async Task DistinguishableCallsAreAccepted(string calls, LanguageVersion version) =>
        await Assert.That(await AnalyzeAsync(Calls(calls), [], false, version)).IsEmpty();

    /// <summary>Each supported API can select its generated implementation using the legacy caller arguments.</summary>
    /// <param name="scenario">A source example shared with the generator and execution tests.</param>
    /// <returns>The analyzer diagnostic assertions.</returns>
    [Test]
    [Arguments("Bind/MultipleBindings")]
    [Arguments("BindCommand/CustomEvent")]
    [Arguments("BindCommand/CommandPropertyExprParam")]
    [Arguments("BindInteraction/DeepPropertyPath")]
    [Arguments("BindOneWay/MultipleBindings")]
    [Arguments("BindTo/WithConverterOverride")]
    [Arguments("BindTwoWay/MixedWithBindOneWay")]
    [Arguments("InvokeCommand/DeepCommandPath")]
    [Arguments("OneWayBind/SinglePropertyWithSelector")]
    [Arguments("ToProperty/FactoryOutResult")]
    [Arguments("ToProperty/PartialEvent")]
    [Arguments("ToProperty/PublicRaiseMethod")]
    [Arguments("ToProperty/NameOf")]
    [Arguments("WhenAny/DeepPropertyChain")]
    [Arguments("WhenAnyObservable/DeepObservableSwitch")]
    [Arguments("WhenAnyValue/MultiPropertyWithSelector")]
    [Arguments("WhenChanged/MultiPropertyWithDeepChains")]
    [Arguments("WhenChanging/MultiPropertyWithSelector")]
    public async Task LegacyDispatchRecognizesEachApi(string scenario)
    {
        var source = SharedSourceReader.ReadScenario(scenario);
        await Assert.That(await AnalyzeAsync(source, [], false, LanguageVersion.CSharp7_3)).IsEmpty();
    }

    /// <summary>A cached notification argument can precede the method that raises the change.</summary>
    /// <returns>The diagnostic assertions.</returns>
    [Test]
    public async Task ToPropertyRaisesWithCachedEventArgs()
    {
        var source = SharedSourceReader.ReadScenario("ToProperty/PublicRaiseMethod")
            .Replace("string propertyName", "PropertyChangedEventArgs args", StringComparison.Ordinal)
            .Replace("new PropertyChangedEventArgs(propertyName)", "args", StringComparison.Ordinal);
        await Assert.That(await AnalyzeAsync(source, [], false, LanguageVersion.CSharp7_3)).IsEmpty();
    }

    /// <summary>Every member ReactiveUI.SourceGenerators adds gets a generated binding, so none of its calls is reported.</summary>
    /// <param name="useReactiveRuntime">Whether to reference the System.Reactive flavour rather than the lean one.</param>
    /// <param name="intercept">Whether the build opts into interceptors.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments(false, false)]
    [Arguments(true, true)]
    public async Task SourceGeneratorsMembers_AreNotReported(bool useReactiveRuntime, bool intercept)
    {
        var result = SourceGeneratorsContractTests.RunBeside(SourceGeneratorsContractTests.Scenario, useReactiveRuntime, intercept);

        var diagnostics = await result.OutputCompilation
            .WithAnalyzers([new analyzer::ReactiveUI.Binding.Analyzer.Analyzers.NoGeneratedBindingAnalyzer()])
            .GetAnalyzerDiagnosticsAsync();

        await Assert.That(diagnostics).IsEmpty();
    }

    /// <summary>A path held in a variable cannot be read, so the call to the stub is reported.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task StoredExpression_IsReported() =>
        await Assert.That((await AnalyzeAsync(Calls("person.WhenChanged(stored);"), [], false, languageVersion: LanguageVersion.CSharp13)).Select(static d => d.Id))
            .IsEquivalentTo([NoGeneratedBinding]);

    /// <summary>A <c>ToProperty</c> overload names its property without an expression tree, and still throws when not generated.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task UngeneratedToProperty_IsReported() =>
        await Assert.That((await AnalyzeAsync(
                Calls("Func<Person, string?> selector = x => x.Name; System.IObservable<string?> source = null!; source.ToProperty(person, selector);"),
                [],
                false,
                languageVersion: LanguageVersion.CSharp13)).Select(static d => d.Id))
            .IsEquivalentTo([NoGeneratedBinding]);

    /// <summary>Methods that do their own work are not reported: an <c>Unsafe</c> overload, and <c>InvokeCommand</c> with a command object.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task MethodsThatRun_AreNotReported() =>
        await Assert.That(await AnalyzeAsync(
                Calls("person.WhenChangedUnsafe(stored); person.WhenChanged(x => x.Name).InvokeCommand(command);"),
                [],
                false,
                languageVersion: LanguageVersion.CSharp13))
            .IsEmpty();

    /// <summary>A method named like a binding API on a type other than the runtime stubs is not reported.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task SameNameOnAnotherType_IsNotReported() =>
        await Assert.That(await AnalyzeAsync(
                $"{Calls("Other.WhenAnyValue(person);")}\npublic static class Other {{ public static void WhenAnyValue(object value) {{ }} }}",
                [],
                false,
                languageVersion: LanguageVersion.CSharp13))
            .IsEmpty();

    /// <summary>A stub declared in an extension block is recognised through its grouping type, read from source.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task ExtensionBlockStub_IsReported()
    {
        const string source = """
            using System;
            using System.Linq.Expressions;

            namespace Stubs
            {
                public static class ReactiveSchedulerExtensions
                {
                    extension<T>(T source)
                    {
                        public IObservable<int> WhenChanged(Func<T, int> property) => throw new InvalidOperationException();
                    }
                }

                public static class Usage
                {
                    public static void Run(string text) => text.WhenChanged(x => x.Length);
                }
            }
            """;

        await Assert.That((await AnalyzeAsync(source, [], false, LanguageVersion.Preview)).Select(static d => d.Id))
            .IsEquivalentTo([NoGeneratedBinding]);
    }

    /// <summary>Places calls in the model's usage method.</summary>
    /// <param name="calls">The calls.</param>
    /// <returns>The source.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string Calls(string calls) => Model.Replace("CALLS", calls, StringComparison.Ordinal);

    /// <summary>Runs the generators, then the analyzer over what they produced.</summary>
    /// <param name="source">The consumer source.</param>
    /// <param name="siblings">Other generators that run in the same pass.</param>
    /// <param name="intercept">Whether the build opts into interceptors.</param>
    /// <param name="languageVersion">The consumer's language version.</param>
    /// <returns>The diagnostics the analyzer reports.</returns>
    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(
        string source,
        ImmutableArray<ISourceGenerator> siblings,
        bool intercept,
        LanguageVersion languageVersion)
    {
        var parseOptions = intercept
            ? TestHelper.InterceptingParseOptionsFor(languageVersion)
            : TestHelper.ParseOptionsFor(languageVersion);
        var compilation = TestHelper.CreateCompilation(source, parseOptions, false, "TestAssembly", []);
        var result = TestHelper.RunGeneratorBeside(compilation, parseOptions, siblings);

        return await result.OutputCompilation
            .WithAnalyzers([new analyzer::ReactiveUI.Binding.Analyzer.Analyzers.NoGeneratedBindingAnalyzer()])
            .GetAnalyzerDiagnosticsAsync()
            .ConfigureAwait(false);
    }

    /// <summary>Stands in for another source generator: it adds a property this generator never sees.</summary>
    /// <remarks>
    /// The property is ordinary output, which other generators do not see. Post-initialization output would be seen by
    /// every generator, which is not how a generator that reads the consumer's code adds members.
    /// </remarks>
    private sealed class NicknameGenerator : IIncrementalGenerator
    {
        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Initialize(IncrementalGeneratorInitializationContext context) =>
            context.RegisterSourceOutput(context.CompilationProvider, static (output, _) => output.AddSource(
                "Nickname.g.cs",
                "namespace App { public partial class Person { public string? Nickname { get; set; } } }"));
    }
}
