// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using ReactiveUI.Binding.SourceGenerators;
using ReactiveUI.Binding.SourceGenerators.Helpers;

namespace ReactiveUI.Binding.Analyzer.Analyzers;

/// <summary>The view models and contracts one compilation's views claim, and the clashes between them (RXUIBIND024).</summary>
internal sealed class ViewClaims
{
    /// <summary>The claims, collected from every file.</summary>
    private readonly ConcurrentQueue<ViewClaim> _claims = new();

    /// <summary>Records that a view serves a view model under a contract.</summary>
    /// <param name="claim">The claim.</param>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    internal void Add(in ViewClaim claim) => _claims.Enqueue(claim);

    /// <summary>Reports the clashes inside this compilation, then those with the assemblies it references.</summary>
    /// <param name="context">The compilation end context.</param>
    internal void Report(in CompilationAnalysisContext context)
    {
        if (_claims.IsEmpty)
        {
            return;
        }

        var claims = new Dictionary<ViewKey, List<ViewClaim>>();
        foreach (var claim in _claims)
        {
            var key = new ViewKey(claim.ViewModel, claim.Contract);
            if (!claims.TryGetValue(key, out var group))
            {
                group = [];
                claims.Add(key, group);
            }

            group.Add(claim);
        }

        var referenced = ReadReferencedViews(context.Compilation, context.CancellationToken);
        foreach (var pair in claims)
        {
            var winner = Winner(pair.Value, context.Compilation);
            ReportWithinCompilation(context, pair.Key, pair.Value, winner);
            ReportAcrossAssemblies(context, pair.Key, winner, referenced);
        }
    }

    /// <summary>Reports a view whose view model and contract a referenced assembly's view also claims.</summary>
    /// <param name="context">The compilation end context.</param>
    /// <param name="key">The view model and contract.</param>
    /// <param name="winner">The view of this compilation that answers.</param>
    /// <param name="referenced">The views the referenced assemblies register.</param>
    private static void ReportAcrossAssemblies(
        in CompilationAnalysisContext context,
        in ViewKey key,
        in ViewClaim winner,
        Dictionary<ViewKey, ReferencedView> referenced)
    {
        if (!referenced.TryGetValue(key, out var other))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            DiagnosticWarnings.CompetingViewsAcrossAssemblies,
            winner.Location,
            winner.View,
            other.View,
            other.Assembly,
            Display(key.ViewModel),
            Describe(key.Contract)));
    }

    /// <summary>Reports each view of a view model and contract that more than one view claims.</summary>
    /// <param name="context">The compilation end context.</param>
    /// <param name="key">The view model and contract.</param>
    /// <param name="claims">The claims on it.</param>
    /// <param name="winner">The claim that answers.</param>
    private static void ReportWithinCompilation(
        in CompilationAnalysisContext context,
        in ViewKey key,
        List<ViewClaim> claims,
        in ViewClaim winner)
    {
        // Every claim by the winning view alone means there is no clash.
        if (OtherView(claims, winner.View) is not { } loser)
        {
            return;
        }

        var reported = new HashSet<string>(StringComparer.Ordinal);
        foreach (var claim in claims)
        {
            if (!reported.Add(claim.View))
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                DiagnosticWarnings.CompetingViews,
                claim.Location,
                claim.View,
                claim.View == winner.View ? loser : winner.View,
                Display(key.ViewModel),
                Describe(key.Contract),
                winner.View));
        }
    }

    /// <summary>Finds a claiming view other than the one named.</summary>
    /// <param name="claims">The claims on one view model and contract.</param>
    /// <param name="view">The view to skip.</param>
    /// <returns>The other view's name, or <see langword="null"/> when there is none.</returns>
    private static string? OtherView(List<ViewClaim> claims, string view)
    {
        foreach (var claim in claims)
        {
            if (claim.View != view)
            {
                return claim.View;
            }
        }

        return null;
    }

    /// <summary>Picks the claim that answers, as the generators do.</summary>
    /// <param name="claims">The claims on one view model and contract.</param>
    /// <param name="compilation">The compilation, whose file order decides between unmarked views.</param>
    /// <returns>The marked view whose name sorts last, or else the unmarked view declared first.</returns>
    private static ViewClaim Winner(List<ViewClaim> claims, Compilation compilation)
    {
        var winner = claims[0];
        for (var i = 1; i < claims.Count; i++)
        {
            if (Beats(claims[i], winner, compilation))
            {
                winner = claims[i];
            }
        }

        return winner;
    }

    /// <summary>Checks whether one claim answers in place of another.</summary>
    /// <param name="claim">The claim.</param>
    /// <param name="other">The claim it is compared with.</param>
    /// <param name="compilation">The compilation.</param>
    /// <returns><see langword="true"/> when the claim wins.</returns>
    private static bool Beats(in ViewClaim claim, in ViewClaim other, Compilation compilation)
    {
        if (claim.IsMarked != other.IsMarked)
        {
            return claim.IsMarked;
        }

        if (claim.IsMarked)
        {
            return string.CompareOrdinal(claim.View, other.View) > 0;
        }

        if (claim.IsDeclaredByAttribute != other.IsDeclaredByAttribute)
        {
            return other.IsDeclaredByAttribute;
        }

        var file = FileOrder(claim.Location, compilation).CompareTo(FileOrder(other.Location, compilation));
        return file != 0 ? file < 0 : claim.Location.SourceSpan.Start < other.Location.SourceSpan.Start;
    }

    /// <summary>Finds where a location's file comes in the compilation.</summary>
    /// <param name="location">A source location.</param>
    /// <param name="compilation">The compilation.</param>
    /// <returns>The file's position.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static int FileOrder(Location location, Compilation compilation) =>
        ((CSharpCompilation)compilation).SyntaxTrees.IndexOf(location.SourceTree!);

    /// <summary>Reads the view registrations recorded in the referenced assemblies that can have views.</summary>
    /// <param name="compilation">The compilation.</param>
    /// <param name="token">The cancellation token.</param>
    /// <returns>One registered view for each view model and contract.</returns>
    /// <remarks>Only the assembly attributes are read, so no type of a referenced assembly is loaded.</remarks>
    private static Dictionary<ViewKey, ReferencedView> ReadReferencedViews(Compilation compilation, CancellationToken token)
    {
        var result = new Dictionary<ViewKey, ReferencedView>();
        foreach (var assembly in compilation.SourceModule.ReferencedAssemblySymbols)
        {
            token.ThrowIfCancellationRequested();
            if (CanHaveViews(assembly))
            {
                AddRecords(assembly, result);
            }
        }

        return result;
    }

    /// <summary>Checks whether an assembly references ReactiveUI or ReactiveUI.Binding.</summary>
    /// <param name="assembly">The assembly.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    private static bool CanHaveViews(IAssemblySymbol assembly)
    {
        foreach (var module in assembly.Modules)
        {
            foreach (var reference in module.ReferencedAssemblies)
            {
                if (reference.Name is "ReactiveUI" or "ReactiveUI.Reactive" or "ReactiveUI.Binding" or "ReactiveUI.Binding.Reactive")
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Adds the view registrations one assembly records.</summary>
    /// <param name="assembly">The assembly.</param>
    /// <param name="result">The registrations so far.</param>
    private static void AddRecords(IAssemblySymbol assembly, Dictionary<ViewKey, ReferencedView> result)
    {
        foreach (var attribute in assembly.GetAttributes())
        {
            if (attribute.AttributeClass is { Name: "AssemblyMetadataAttribute" }
                && attribute.ConstructorArguments is [{ Value: ViewRegistrationRecord.MetadataName }, { Value: string record }]
                && ViewRegistrationRecord.TryParse(record, out var viewModel, out var view, out var contract))
            {
                result[new(viewModel, contract ?? string.Empty)] = new(Display(view), assembly.Name);
            }
        }
    }

    /// <summary>Writes a fully qualified name without its <c>global::</c> qualifier.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The name for a message.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static string Display(string name) => name.Replace("global::", string.Empty);

    /// <summary>Words a contract for a message.</summary>
    /// <param name="contract">The contract; an empty string for none.</param>
    /// <returns>The words.</returns>
    private static string Describe(string contract) => contract.Length == 0 ? "with no contract" : $"under the contract '{contract}'";

    /// <summary>One view's claim on a view model and contract.</summary>
    /// <param name="ViewModel">The fully qualified view model type.</param>
    /// <param name="Contract">The contract; an empty string for none.</param>
    /// <param name="View">The fully qualified view type, without <c>global::</c>.</param>
    /// <param name="Location">Where the view is declared.</param>
    /// <param name="IsMarked">Whether <c>[RegisterView]</c> makes the claim.</param>
    /// <param name="IsDeclaredByAttribute">Whether the view model comes from <c>[IViewFor]</c>.</param>
    internal readonly record struct ViewClaim(
        string ViewModel,
        string Contract,
        string View,
        Location Location,
        bool IsMarked,
        bool IsDeclaredByAttribute);

    /// <summary>One view model under one contract.</summary>
    /// <param name="ViewModel">The fully qualified view model type.</param>
    /// <param name="Contract">The contract; an empty string for none.</param>
    private readonly record struct ViewKey(string ViewModel, string Contract);

    /// <summary>A view a referenced assembly registers.</summary>
    /// <param name="View">The view type's name.</param>
    /// <param name="Assembly">The assembly's name.</param>
    private readonly record struct ReferencedView(string View, string Assembly);
}
