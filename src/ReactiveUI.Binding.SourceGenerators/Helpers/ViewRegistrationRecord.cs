// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveUI.Binding.SourceGenerators.Helpers;

/// <summary>The assembly metadata that records one view registration.</summary>
/// <remarks>The generator writes it and the analyzer reads it from referenced assemblies.</remarks>
internal static class ViewRegistrationRecord
{
    /// <summary>The name <c>AssemblyMetadataAttribute</c> gives a view registration.</summary>
    internal const string MetadataName ="ReactiveUI.Binding.View";

    /// <summary>Separates the parts of a record. No type name contains it.</summary>
    private const char Separator = '|';

    /// <summary>The number of parts in a record.</summary>
    private const int Parts = 3;

    /// <summary>Writes one record.</summary>
    /// <param name="viewModel">The fully qualified view model type.</param>
    /// <param name="view">The fully qualified view type.</param>
    /// <param name="contract">The contract, or <see langword="null"/> for none.</param>
    /// <returns>The record; the contract comes last, because it may hold any character.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    internal static string Format(string viewModel, string view, string? contract) =>
        string.Concat(viewModel, "|", view, "|", contract);

    /// <summary>Reads one record.</summary>
    /// <param name="record">The record.</param>
    /// <param name="viewModel">The fully qualified view model type.</param>
    /// <param name="view">The fully qualified view type.</param>
    /// <param name="contract">The contract, or <see langword="null"/> for none.</param>
    /// <returns><see langword="true"/> when the value is a record.</returns>
    internal static bool TryParse(string record, out string viewModel, out string view, out string? contract)
    {
        var parts = record.Split([Separator], Parts);
        var parsed = parts.Length == Parts;
        viewModel = parsed ? parts[0] : string.Empty;
        view = parsed ? parts[1] : string.Empty;
        contract = parsed && parts[2].Length > 0 ? parts[2] : null;
        return parsed;
    }
}
