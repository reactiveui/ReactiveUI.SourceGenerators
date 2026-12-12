// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.SourceGenerators.Android;
using ReactiveUI.SourceGenerators.WinForms;

namespace ReactiveUI.SourceGenerator.Tests.Fuzzing;

/// <summary>
/// Runs every attribute generator over one program and fails when a generator throws, names two files alike,
/// writes code that does not compile, writes different code on a second run, or reruns after an unrelated edit.
/// </summary>
internal static class GeneratorFuzzHarness
{
    /// <summary>The number of programs sampled when <c>CsCheck_Iter</c> is not set.</summary>
    private const long DefaultIterations = 24;

    /// <summary>The source added for the unrelated edit; it declares nothing any generator reads.</summary>
    private const string UnrelatedSource = "namespace Unrelated { internal static class Edit { } }";

    /// <summary>Gets the number of programs each fuzz test samples, overridable with the <c>CsCheck_Iter</c> variable.</summary>
    internal static long Iterations { get; } =
        long.TryParse(Environment.GetEnvironmentVariable("CsCheck_Iter"), out var iterations) && iterations > 0 ? iterations : DefaultIterations;

    /// <summary>
    /// Samples programs and checks each one with <see cref="Verify"/>. Every fuzz test goes through here, so the
    /// sampling settings (the iteration count, and CsCheck's <c>CsCheck_Seed</c> replay) are shared.
    /// </summary>
    /// <param name="programs">The program generator.</param>
    /// <param name="versions">The language versions a program is compiled at.</param>
    /// <returns>A task that completes when every sampled program has been checked.</returns>
    /// <remarks>One thread per test: TUnit already runs the fuzz tests in parallel, and each sample builds whole compilations.</remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Task CheckAsync(Gen<AttributeProgram> programs, LanguageVersion[] versions) =>
        Gen.Select(programs, Gen.OneOf(versions)).SampleAsync(
            static (program, version) =>
            {
                Verify(program, version);
                return Task.CompletedTask;
            },
            iter: Iterations,
            threads: 1);

    /// <summary>Runs every generator over one program and throws with every defect found.</summary>
    /// <param name="program">The program.</param>
    /// <param name="version">The language version.</param>
    /// <exception cref="InvalidOperationException">A generator misbehaved on the program.</exception>
    internal static void Verify(AttributeProgram program, LanguageVersion version)
    {
        var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(version);
        var compilation = CreateCompilation(program, parseOptions);
        var failures = new List<string>();

        var driver = CreateDriver(parseOptions).RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);
        var run = driver.GetRunResult();
        CheckResults(run, failures);
        CheckCompiles(output, failures);
        CheckDeterministic(run, CreateDriver(parseOptions).RunGenerators(compilation).GetRunResult(), failures);
        CheckCachedAfterUnrelatedEdit(driver, compilation, parseOptions, failures);

        if (failures.Count > 0)
        {
            throw new InvalidOperationException($"C# {version.ToDisplayString()}, {program}\n{string.Join("\n", failures)}");
        }
    }

    /// <summary>Creates the program's compilation, with the Windows desktop stubs the view and host snippets need.</summary>
    /// <param name="program">The program.</param>
    /// <param name="parseOptions">The parse options.</param>
    /// <returns>The compilation.</returns>
    /// <remarks>The stubs are written in C# 9, and only the C# 12 programs use them, so older programs go without.</remarks>
    internal static CSharpCompilation CreateCompilation(AttributeProgram program, CSharpParseOptions parseOptions)
    {
        var trees = parseOptions.LanguageVersion >= LanguageVersion.CSharp9
            ? new[]
            {
                CSharpSyntaxTree.ParseText(program.Source, parseOptions, path: "Program.cs"),
                CSharpSyntaxTree.ParseText(TestCompilationReferences.WindowsDesktopStubs, parseOptions, path: "WindowsDesktopStubs.cs"),
            }
            : [CSharpSyntaxTree.ParseText(program.Source, parseOptions, path: "Program.cs")];
        return CSharpCompilation.Create(
            program.AssemblyName,
            trees,
            TestCompilationReferences.CreatePortableDefault(),
            new(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: parseOptions.LanguageVersion >= LanguageVersion.CSharp8 ? NullableContextOptions.Enable : NullableContextOptions.Disable,
                deterministic: true));
    }

    /// <summary>Creates a driver over every attribute generator, tracking its steps.</summary>
    /// <param name="parseOptions">The parse options generated files are parsed with.</param>
    /// <returns>The driver.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static CSharpGeneratorDriver CreateDriver(CSharpParseOptions parseOptions) =>
        CSharpGeneratorDriver.Create(
            [
                new ReactiveGenerator().AsSourceGenerator(),
                new ReactiveCommandGenerator().AsSourceGenerator(),
                new ReactiveObjectGenerator().AsSourceGenerator(),
                new IViewForGenerator().AsSourceGenerator(),
                new BindableDerivedListGenerator().AsSourceGenerator(),
                new ReactiveCollectionGenerator().AsSourceGenerator(),
                new RoutedControlHostGenerator().AsSourceGenerator(),
                new ViewModelControlHostGenerator().AsSourceGenerator(),
                new RegisterViewGenerator().AsSourceGenerator(),
                new AutoPersistGenerator().AsSourceGenerator(),
                new ReactiveValidationGenerator().AsSourceGenerator(),
                new WireUpControlsGenerator().AsSourceGenerator(),
            ],
            parseOptions: parseOptions,
            driverOptions: new(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

    /// <summary>Records a generator that threw, reported an error, or named two of its files alike.</summary>
    /// <param name="run">The run.</param>
    /// <param name="failures">The failures found so far.</param>
    private static void CheckResults(GeneratorDriverRunResult run, List<string> failures)
    {
        foreach (var result in run.Results)
        {
            var name = result.Generator.GetGeneratorType().Name;
            if (result.Exception is { } exception)
            {
                failures.Add($"{name} threw: {exception}");
            }

            var hints = new HashSet<string>(StringComparer.Ordinal);
            foreach (var source in result.GeneratedSources)
            {
                if (!hints.Add(source.HintName))
                {
                    failures.Add($"{name} wrote two files named {source.HintName}");
                }
            }

            foreach (var diagnostic in result.Diagnostics)
            {
                if (diagnostic.Severity == DiagnosticSeverity.Error)
                {
                    failures.Add($"{name} reported {diagnostic}");
                }
            }
        }
    }

    /// <summary>Records every error in the compilation the generators produced.</summary>
    /// <param name="output">The compilation with every generated file added.</param>
    /// <param name="failures">The failures found so far.</param>
    private static void CheckCompiles(Compilation output, List<string> failures)
    {
        foreach (var diagnostic in output.GetDiagnostics())
        {
            if (diagnostic.Severity == DiagnosticSeverity.Error)
            {
                failures.Add($"does not compile: {diagnostic} in {diagnostic.Location.SourceTree?.FilePath}");
            }
        }
    }

    /// <summary>Records a file whose text differs between two runs over the same compilation.</summary>
    /// <param name="first">The first run.</param>
    /// <param name="second">The second run, from a new driver.</param>
    /// <param name="failures">The failures found so far.</param>
    private static void CheckDeterministic(GeneratorDriverRunResult first, GeneratorDriverRunResult second, List<string> failures)
    {
        var expected = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var tree in first.GeneratedTrees)
        {
            expected[tree.FilePath] = tree.ToString();
        }

        foreach (var tree in second.GeneratedTrees)
        {
            if (!expected.TryGetValue(tree.FilePath, out var text) || !string.Equals(text, tree.ToString(), StringComparison.Ordinal))
            {
                failures.Add($"not deterministic: {tree.FilePath}");
            }
        }

        if (first.GeneratedTrees.Length != second.GeneratedTrees.Length)
        {
            failures.Add($"not deterministic: {first.GeneratedTrees.Length} files, then {second.GeneratedTrees.Length}");
        }
    }

    /// <summary>Records any output that a generator wrote again after an edit none of them reads.</summary>
    /// <param name="driver">The driver after its first run.</param>
    /// <param name="compilation">The compilation of the first run.</param>
    /// <param name="parseOptions">The parse options.</param>
    /// <param name="failures">The failures found so far.</param>
    private static void CheckCachedAfterUnrelatedEdit(GeneratorDriver driver, Compilation compilation, CSharpParseOptions parseOptions, List<string> failures)
    {
        var edited = compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText(UnrelatedSource, parseOptions, path: "Unrelated.cs"));
        foreach (var result in driver.RunGenerators(edited).GetRunResult().Results)
        {
            foreach (var step in result.TrackedOutputSteps)
            {
                foreach (var run in step.Value)
                {
                    foreach (var (_, reason) in run.Outputs)
                    {
                        if (reason is not IncrementalStepRunReason.Cached and not IncrementalStepRunReason.Unchanged)
                        {
                            failures.Add($"{result.Generator.GetGeneratorType().Name} {step.Key} was {reason} after an unrelated edit");
                        }
                    }
                }
            }
        }
    }
}
