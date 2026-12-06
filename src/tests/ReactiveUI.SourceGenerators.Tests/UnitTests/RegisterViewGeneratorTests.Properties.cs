// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.SourceGenerator.Tests.Fuzzing;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Checks view registration against arbitrary assembly names and contracts.</summary>
public partial class RegisterViewGeneratorTests
{
    /// <summary>Characters that stress names and literals: separators, quotes, escapes, digits, keywords' letters and non-ASCII.</summary>
    private const string AwkwardCharacters = "ab.-_ 1\"\\\n\téǆΔ‍$@{}";

    /// <summary>How many more names the cheap name tests sample than the compiling tests do.</summary>
    private const long NameSampleFactor = 10;

    /// <summary>Strings drawn mostly from awkward characters, with any character now and then.</summary>
    private static readonly Gen<string> AwkwardStrings = Gen.Frequency(
        (4, Gen.String[Gen.Char[AwkwardCharacters], 0, 24]),
        (1, Gen.String),
        (1, Gen.OneOf("class", "event", "1st", "My-App.1st", "a..b", ".", "_", "@class")));

    /// <summary>The language versions either side of the module initializer.</summary>
    private static readonly LanguageVersion[] Versions = [LanguageVersion.CSharp7_3, LanguageVersion.CSharp8, LanguageVersion.CSharp9, LanguageVersion.CSharp12, LanguageVersion.Preview];

    /// <summary>
    /// Assembly names the compiler accepts. It rejects a quote, a backslash or a control character (CS8203), so these
    /// are drawn without them and checked.
    /// </summary>
    private static readonly Gen<string> AssemblyNames = Gen.Frequency(
            (4, Gen.String[Gen.Char["ab.-_ 1éǆΔ$@{}"], 1, 24]),
            (1, Gen.OneOf("class", "event", "1st", "My-App.1st", "a..b", ".", "_", "@class")))
        .Where(static name => string.IsNullOrWhiteSpace(name) || !CSharpCompilation.Create(name).GetDiagnostics().Any(static d => d.Id == "CS8203"));

    /// <summary>Whatever the assembly name, the builder class and method names are valid identifiers.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task ToIdentifier_AnyName_MakesValidBuilderNames() =>
        AwkwardStrings.SampleAsync(
            static async name =>
            {
                var identifier = RegisterViewGenerator.ToIdentifier(name);
                await Assert.That(SyntaxFacts.IsValidIdentifier(RegisterViewGenerator.BuilderClassPrefix + identifier)).IsTrue().Because(identifier);
                await Assert.That(SyntaxFacts.IsValidIdentifier(RegisterViewGenerator.BuilderMethodPrefix + identifier)).IsTrue().Because(identifier);
            },
            iter: GeneratorFuzzHarness.Iterations * NameSampleFactor);

    /// <summary>Whatever the assembly name, every namespace segment is a valid identifier and none is a keyword.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task ToNamespaceSegments_AnyName_IsAValidNamespace() =>
        AwkwardStrings.SampleAsync(
            static async name =>
            {
                foreach (var segment in RegisterViewGenerator.ToNamespaceSegments(name).Split('.'))
                {
                    await Assert.That(SyntaxFacts.IsValidIdentifier(segment)).IsTrue().Because(segment);
                    await Assert.That(SyntaxFacts.GetKeywordKind(segment)).IsEqualTo(SyntaxKind.None).Because(segment);
                }
            },
            iter: GeneratorFuzzHarness.Iterations * NameSampleFactor);

    /// <summary>
    /// Whatever the assembly name and contract, at any language version, the generators write compiling, deterministic
    /// and cached output.
    /// </summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task AnyAssemblyNameAndContract_GeneratesCompilingStableOutput() =>
        Gen.Select(AssemblyNames, AwkwardStrings, Gen.Bool, Gen.OneOf(Versions)).SampleAsync(
            static (assembly, contract, singleton, version) =>
            {
                var literal = SymbolDisplay.FormatLiteral(contract, quote: true);
                var source = $$"""
                    using ReactiveUI;
                    using ReactiveUI.Binding;
                    using ReactiveUI.SourceGenerators;

                    namespace TestNs
                    {
                        public sealed class FuzzViewModel : ReactiveObject { }

                        [RegisterView(Contract = {{literal}}, IsSingleton = {{(singleton ? "true" : "false")}})]
                        public sealed class FuzzView : IViewFor<FuzzViewModel>
                        {
                            public FuzzViewModel ViewModel { get; set; }
                            object IViewFor.ViewModel { get => ViewModel; set => ViewModel = (FuzzViewModel)value; }
                        }

                        [RegisterView]
                        public sealed class PlainView : IViewFor<FuzzViewModel>
                        {
                            public FuzzViewModel ViewModel { get; set; }
                            object IViewFor.ViewModel { get => ViewModel; set => ViewModel = (FuzzViewModel)value; }
                        }
                    }
                    """;

                // A blank name is the anonymous assembly the generator names itself.
                GeneratorFuzzHarness.Verify(new(string.IsNullOrWhiteSpace(assembly) ? "Anonymous" : assembly, source), version);
                return Task.CompletedTask;
            },
            iter: GeneratorFuzzHarness.Iterations,
            threads: 1);
}
