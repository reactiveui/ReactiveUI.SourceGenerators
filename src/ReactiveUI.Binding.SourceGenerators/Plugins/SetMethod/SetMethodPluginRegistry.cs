// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using ReactiveUI.Binding.SourceGenerators.Models;

namespace ReactiveUI.Binding.SourceGenerators.Plugins.SetMethod;

/// <summary>Selects the strongest eligible typed setter, preserving declaration order on ties.</summary>
internal static class SetMethodPluginRegistry
{
    /// <summary>The known native setter mechanisms.</summary>
    private static readonly ISetMethodPlugin[] Plugins = [new PanelSetMethodPlugin(), new TableLayoutSetMethodPlugin()];

    /// <summary>Compares the native candidates for the actual source and destination types.</summary>
    /// <param name="source">The incoming value type.</param>
    /// <param name="target">The collection type.</param>
    /// <returns>The eligible mechanism, or null.</returns>
    /// <remarks>
    /// Each plugin matches one exact native collection type, so at most one can claim a target and the first claim
    /// is the only one.
    /// </remarks>
    internal static SetMethodInfo? Select(ITypeSymbol? source, ITypeSymbol? target)
    {
        if (source is null || target is null)
        {
            return null;
        }

        foreach (var plugin in Plugins)
        {
            if (plugin.Select(source, target) is { } candidate)
            {
                return candidate;
            }
        }

        return null;
    }
}
