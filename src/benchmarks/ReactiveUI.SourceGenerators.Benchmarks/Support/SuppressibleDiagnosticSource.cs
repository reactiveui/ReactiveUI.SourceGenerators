// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ReactiveUI.SourceGenerators.Benchmarks.Support;

/// <summary>
/// Compiles a synthetic <see cref="DiagnosticAnalyzer"/> that reports the diagnostics the package's suppressors exist
/// to silence, on every field and method, so a benchmark has something for them to decide on without referencing a
/// third-party analyzer or declaring shipped-rule descriptors inside the benchmark project itself.
/// </summary>
internal static class SuppressibleDiagnosticSource
{
    /// <summary>The synthetic analyzer source compiled once beside the benchmark assembly.</summary>
    private const string AnalyzerSource = """
        using System.Collections.Immutable;
        using Microsoft.CodeAnalysis;
        using Microsoft.CodeAnalysis.Diagnostics;

        [DiagnosticAnalyzer(LanguageNames.CSharp)]
        public sealed class SyntheticSuppressibleDiagnosticAnalyzer : DiagnosticAnalyzer
        {
            private static readonly DiagnosticDescriptor ReadOnlyFieldRecommendation = new(
                "RCS1169",
                "Make field read-only",
                "Make field read-only",
                "Roslynator",
                DiagnosticSeverity.Info,
                isEnabledByDefault: true);

            private static readonly DiagnosticDescriptor StaticMemberRecommendation = new(
                "CA1822",
                "Mark members as static",
                "Mark members as static",
                "Performance",
                DiagnosticSeverity.Info,
                isEnabledByDefault: true);

            public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
                [ReadOnlyFieldRecommendation, StaticMemberRecommendation];

            public override void Initialize(AnalysisContext context)
            {
                context.EnableConcurrentExecution();
                context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
                context.RegisterSymbolAction(static symbolContext => Report(in symbolContext), SymbolKind.Field, SymbolKind.Method);
            }

            private static void Report(in SymbolAnalysisContext context)
            {
                var descriptor = context.Symbol.Kind == SymbolKind.Field ? ReadOnlyFieldRecommendation : StaticMemberRecommendation;
                foreach (var location in context.Symbol.Locations)
                {
                    if (location.IsInSource)
                    {
                        context.ReportDiagnostic(Diagnostic.Create(descriptor, location));
                    }
                }
            }
        }
        """;

    /// <summary>Gets the compiled synthetic analyzer instance.</summary>
    internal static DiagnosticAnalyzer Instance { get; } = CreateAnalyzer();

    /// <summary>Compiles and instantiates the synthetic analyzer once per process.</summary>
    /// <returns>The synthetic analyzer instance.</returns>
    /// <exception cref="InvalidOperationException">The synthetic analyzer failed to compile or instantiate.</exception>
    private static DiagnosticAnalyzer CreateAnalyzer()
    {
        var syntaxTree = CSharpSyntaxTree.ParseText(
            AnalyzerSource,
            CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp13));
        MetadataReference[] references =
        [
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),

            // Roslyn's own assemblies name their base types through this facade.
            MetadataReference.CreateFromFile(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "System.Runtime.dll")),
            MetadataReference.CreateFromFile(typeof(System.Collections.Immutable.ImmutableArray).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(DiagnosticAnalyzer).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(CSharpCompilation).Assembly.Location),
        ];

        var compilation = CSharpCompilation.Create(
            "SyntheticSuppressibleDiagnosticAnalyzerAssembly",
            [syntaxTree],
            references,
            new(OutputKind.DynamicallyLinkedLibrary));

        var analyzerPath = Path.Combine(AppContext.BaseDirectory, "SyntheticSuppressibleDiagnosticAnalyzer.dll");
        var emitResult = compilation.Emit(analyzerPath);
        if (!emitResult.Success)
        {
            throw new InvalidOperationException(string.Join(Environment.NewLine, emitResult.Diagnostics));
        }

        var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(analyzerPath);
        var analyzerType = assembly.GetType("SyntheticSuppressibleDiagnosticAnalyzer")
            ?? throw new InvalidOperationException("Could not load SyntheticSuppressibleDiagnosticAnalyzer.");

        return (DiagnosticAnalyzer?)Activator.CreateInstance(analyzerType)
            ?? throw new InvalidOperationException("Could not instantiate SyntheticSuppressibleDiagnosticAnalyzer.");
    }
}
