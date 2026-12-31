// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using ReactiveUI.SourceGenerators.Diagnostics.Suppressions;

namespace ReactiveUI.SourceGenerator.Tests.Fuzzing;

/// <summary>
/// Runs every attribute analyzer and suppressor over one program, then every code fix on what they report, and fails
/// when an analyzer or a fix throws, or a fix leaves a syntax error the program did not have.
/// </summary>
internal static class AnalyzerFuzzHarness
{
    /// <summary>The ID the compiler reports an analyzer exception with.</summary>
    private const string AnalyzerExceptionId = "AD0001";

    /// <summary>The file name of the program under test.</summary>
    private const string ProgramPath = "Program.cs";

    /// <summary>Every analyzer and suppressor of the attribute family.</summary>
    private static readonly ImmutableArray<DiagnosticAnalyzer> Analyzers =
    [
        new ReactiveAttributeMisuseAnalyzer(),
        new ReactiveFieldAnalyzer(),
        new ReactiveCommandAnalyzer(),
        new ControlHostAnalyzer(),
        new PropertyToReactiveFieldAnalyzer(),
        new ViewRegistrationAnalyzer(),
        new ReactiveAttributeWithFieldTargetDiagnosticSuppressor(),
        new ReactiveAttributeWithPropertyTargetDiagnosticSuppressor(),
        new ReactiveCommandMethodDoesNotNeedToBeStaticDiagnosticSuppressor(),
        new ReactiveFieldDoesNotNeedToBeReadOnlyDiagnosticSuppressor(),
        new ReactiveCommandAttributeWithFieldOrPropertyTargetDiagnosticSuppressor(),
    ];

    /// <summary>Every code fix of the attribute family.</summary>
    private static readonly CodeFixProvider[] Fixers =
    [
        new PropertyToReactiveFieldCodeFixProvider(),
        new ReactiveAttributeMisuseCodeFixProvider(),
        new ReactiveFieldCodeFixProvider(),
    ];

    /// <summary>Samples programs and checks each one with <see cref="VerifyAsync"/>.</summary>
    /// <param name="programs">The program generator.</param>
    /// <param name="versions">The language versions a program is compiled at.</param>
    /// <returns>A task that completes when every sampled program has been checked.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Task CheckAsync(Gen<AttributeProgram> programs, LanguageVersion[] versions) =>
        Gen.Select(programs, Gen.OneOf(versions)).SampleAsync(
            VerifyAsync,
            iter: GeneratorFuzzHarness.Iterations,
            threads: 1);

    /// <summary>Analyzes one program, applies every fix offered, and throws with every defect found.</summary>
    /// <param name="program">The program.</param>
    /// <param name="version">The language version.</param>
    /// <returns>The number of fixes applied.</returns>
    /// <exception cref="InvalidOperationException">An analyzer, suppressor or code fix misbehaved on the program.</exception>
    internal static async Task<int> VerifyAsync(AttributeProgram program, LanguageVersion version)
    {
        var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(version);
        var compilation = GeneratorFuzzHarness.CreateCompilation(program, parseOptions);
        var failures = new List<string>();

        var diagnostics = await compilation.WithAnalyzers(Analyzers).GetAllDiagnosticsAsync();
        foreach (var diagnostic in diagnostics)
        {
            if (diagnostic.Id == AnalyzerExceptionId)
            {
                failures.Add($"analyzer threw: {diagnostic}");
            }
        }

        var applied = await CheckFixesAsync(compilation, parseOptions, diagnostics, failures);

        if (failures.Count > 0)
        {
            throw new InvalidOperationException($"C# {version.ToDisplayString()}, {program}\n{string.Join("\n", failures)}");
        }

        return applied;
    }

    /// <summary>Applies every fix offered for a diagnostic in the program and records a fix that breaks its syntax.</summary>
    /// <param name="compilation">The program's compilation.</param>
    /// <param name="parseOptions">The parse options.</param>
    /// <param name="diagnostics">Everything the analyzers and the compiler reported.</param>
    /// <param name="failures">The failures found so far.</param>
    /// <returns>The number of fixes applied.</returns>
    private static async Task<int> CheckFixesAsync(
        Compilation compilation,
        CSharpParseOptions parseOptions,
        ImmutableArray<Diagnostic> diagnostics,
        List<string> failures)
    {
        using var workspace = new AdhocWorkspace();
        var project = workspace.CurrentSolution
            .AddProject("Fuzz", compilation.AssemblyName!, LanguageNames.CSharp)
            .WithParseOptions(parseOptions)
            .WithCompilationOptions(compilation.Options)
            .AddMetadataReferences(compilation.References);
        Document? document = null;
        foreach (var tree in compilation.SyntaxTrees)
        {
            var added = project.AddDocument(tree.FilePath, await tree.GetTextAsync(), filePath: tree.FilePath);
            project = added.Project;
            document = tree.FilePath == ProgramPath ? added : document;
        }

        var program = project.GetDocument(document!.Id)!;
        var syntaxErrors = CountSyntaxErrors(await program.GetSyntaxTreeAsync());
        var applied = 0;
        foreach (var diagnostic in diagnostics)
        {
            if (diagnostic.Location.SourceTree?.FilePath != ProgramPath)
            {
                continue;
            }

            foreach (var fixer in Fixers)
            {
                if (!fixer.FixableDiagnosticIds.Contains(diagnostic.Id))
                {
                    continue;
                }

                applied += await ApplyFixesAsync(fixer, program, diagnostic, syntaxErrors, failures);
            }
        }

        return applied;
    }

    /// <summary>Applies each fix one fixer offers for one diagnostic.</summary>
    /// <param name="fixer">The code fix provider.</param>
    /// <param name="program">The program document.</param>
    /// <param name="diagnostic">The diagnostic to fix.</param>
    /// <param name="syntaxErrors">The syntax errors the program had before the fix.</param>
    /// <param name="failures">The failures found so far.</param>
    /// <returns>The number of fixes applied.</returns>
    private static async Task<int> ApplyFixesAsync(CodeFixProvider fixer, Document program, Diagnostic diagnostic, int syntaxErrors, List<string> failures)
    {
        var name = fixer.GetType().Name;
        var actions = new List<CodeAction>();
        var applied = 0;
        try
        {
            await fixer.RegisterCodeFixesAsync(new(program, diagnostic, (action, _) => actions.Add(action), CancellationToken.None));
            foreach (var action in actions)
            {
                foreach (var operation in await action.GetOperationsAsync(CancellationToken.None))
                {
                    if (operation is not ApplyChangesOperation apply)
                    {
                        continue;
                    }

                    applied++;
                    var fixedTree = await apply.ChangedSolution.GetDocument(program.Id)!.GetSyntaxTreeAsync();
                    if (CountSyntaxErrors(fixedTree) > syntaxErrors)
                    {
                        failures.Add($"{name} broke the syntax fixing {diagnostic}:\n{fixedTree}");
                    }
                }
            }
        }
        catch (Exception exception)
        {
            failures.Add($"{name} threw fixing {diagnostic}: {exception}");
        }

        return applied;
    }

    /// <summary>Counts the syntax errors in a tree.</summary>
    /// <param name="tree">The tree.</param>
    /// <returns>The number of syntax errors.</returns>
    private static int CountSyntaxErrors(SyntaxTree? tree)
    {
        var count = 0;
        foreach (var diagnostic in tree!.GetDiagnostics())
        {
            if (diagnostic.Severity == DiagnosticSeverity.Error)
            {
                count++;
            }
        }

        return count;
    }
}
