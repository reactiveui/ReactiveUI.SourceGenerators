// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using ReactiveUI.SourceGenerators.Benchmarks.Support;

namespace ReactiveUI.SourceGenerators.Benchmarks;

/// <summary>Measures what one keystroke costs <see cref="RegisterViewGenerator"/> once its driver is warm.</summary>
/// <remarks>
/// The registration target is read from the compilation, which changes on every edit. A project that marks no view
/// should pay nothing for it, so the corpus with views is measured beside one without.
/// </remarks>
[MemoryDiagnoser]
public class RegisterViewEditBenchmarks
{
    /// <summary>How many times each mock file is repeated, each copy in its own namespace.</summary>
    private const int Copies = 20;

    /// <summary>The noise file every corpus holds and no generator reads.</summary>
    private const string EditedTree = "Noise0.cs";

    /// <summary>The member the edit changes.</summary>
    private const string EditTarget = "public override string ToString() => Customer ?? string.Empty;";

    /// <summary>The member after the edit.</summary>
    private const string EditResult = "public override string ToString() => Customer ?? \"none\";";

    /// <summary>The warm driver, run once over the original compilation.</summary>
    private GeneratorDriver _warm = null!;

    /// <summary>The compilation after the edit.</summary>
    private Compilation _edited = null!;

    /// <summary>Gets the corpora: the views, or only the noise every corpus shares.</summary>
    public static IEnumerable<string> Corpora => [GeneratorCatalog.RegisterViewCorpus, "Noise"];

    /// <summary>Gets or sets the corpus.</summary>
    [ParamsSource(nameof(Corpora))]
    public string Corpus { get; set; } = GeneratorCatalog.RegisterViewCorpus;

    /// <summary>Builds the compilation, warms a driver over it, and makes the edited compilation.</summary>
    /// <exception cref="InvalidOperationException">The noise file no longer holds the edited member.</exception>
    [GlobalSetup]
    public void Setup()
    {
        var compilation = GeneratorHarness.BuildCompilation(Corpus, Copies);
        _warm = GeneratorHarness.CreateDriver(GeneratorCatalog.RegisterViewCorpus).RunGenerators(compilation);
        var tree = compilation.SyntaxTrees.Single(static t => Path.GetFileName(t.FilePath) == EditedTree);
        var text = tree.GetText().ToString();
        if (!text.Contains(EditTarget, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"{EditedTree} no longer contains the member the edit changes.");
        }

        _edited = compilation.ReplaceSyntaxTree(tree, tree.WithChangedText(SourceText.From(text.Replace(EditTarget, EditResult, StringComparison.Ordinal))));
    }

    /// <summary>Reruns the warm driver over the edited compilation.</summary>
    /// <returns>The number of generated files, so the work cannot be optimized away.</returns>
    [Benchmark]
    public int RerunAfterUnrelatedEdit()
    {
        var files = 0;
        foreach (var result in _warm.RunGenerators(_edited).GetRunResult().Results)
        {
            files += result.GeneratedSources.Length;
        }

        return files;
    }
}
