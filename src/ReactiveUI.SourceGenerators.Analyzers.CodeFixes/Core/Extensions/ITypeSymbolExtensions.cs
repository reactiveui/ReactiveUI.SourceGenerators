// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Text;
using Microsoft.CodeAnalysis;

namespace ReactiveUI.SourceGenerators.CodeFixers.Extensions;

/// <summary>Extension methods for the <see cref="ITypeSymbol"/> type.</summary>
internal static class ITypeSymbolExtensions
{
    /// <summary>Extension methods for <see cref="ITypeSymbol"/> instances.</summary>
    /// <param name="typeSymbol">The type symbol to extend.</param>
    extension(ITypeSymbol typeSymbol)
    {
        /// <summary>Checks whether a type symbol inherits from a specified type.</summary>
        /// <param name="name">The full name of the type to check for inheritance.</param>
        /// <returns>Whether the type symbol inherits from <paramref name="name"/>.</returns>
        internal bool InheritsFromFullyQualifiedMetadataName(string name)
        {
            var baseType = typeSymbol.BaseType;

            while (baseType is not null)
            {
                if (baseType.HasFullyQualifiedMetadataName(name))
                {
                    return true;
                }

                baseType = baseType.BaseType;
            }

            return false;
        }

        /// <summary>Checks whether a type symbol implements a specified interface.</summary>
        /// <param name="name">The full name of the interface to check for implementation.</param>
        /// <returns>Whether the type symbol implements <paramref name="name"/>.</returns>
        internal bool ImplementsFullyQualifiedMetadataName(string name)
        {
            foreach (var implementedInterface in typeSymbol.AllInterfaces)
            {
                if (implementedInterface.HasFullyQualifiedMetadataName(name))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Checks whether a type symbol has or inherits a specified attribute.</summary>
        /// <param name="name">The name of the attribute to look for.</param>
        /// <returns>Whether the type symbol has an attribute with the specified type name.</returns>
        internal bool HasOrInheritsAttributeWithFullyQualifiedMetadataName(string name)
        {
            for (var currentType = typeSymbol; currentType is not null; currentType = currentType.BaseType)
            {
                if (currentType.HasAttributeWithFullyQualifiedMetadataName(name))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Checks whether a type symbol has a specified fully qualified metadata name.</summary>
        /// <param name="name">The full name to check.</param>
        /// <returns>Whether the type symbol has a full name equal to <paramref name="name"/>.</returns>
        internal bool HasFullyQualifiedMetadataName(string name)
        {
            var builder = new StringBuilder();

            AppendFullyQualifiedMetadataName(typeSymbol, builder);

            return builder.ToString().StartsWith(name, StringComparison.Ordinal);
        }
    }

    /// <summary>Appends a symbol's fully qualified metadata name to a target builder.</summary>
    /// <param name="symbol">The symbol whose metadata name will be appended.</param>
    /// <param name="builder">The target builder.</param>
    /// <remarks>
    /// Called for named types, whose containers are namespaces and types. A type or namespace in the global namespace
    /// starts the name, one in another namespace follows it with a dot, and a nested type follows its container with a plus.
    /// </remarks>
    private static void AppendFullyQualifiedMetadataName(ISymbol symbol, StringBuilder builder)
    {
        switch (symbol.ContainingSymbol)
        {
            case INamespaceSymbol { IsGlobalNamespace: true }:
                {
                    _ = builder.Append(symbol.MetadataName);
                    return;
                }

            case INamespaceSymbol containingNamespace:
                {
                    AppendFullyQualifiedMetadataName(containingNamespace, builder);
                    _ = builder.Append('.').Append(symbol.MetadataName);
                    return;
                }

            default:
                {
                    AppendFullyQualifiedMetadataName(symbol.ContainingSymbol, builder);
                    _ = builder.Append('+').Append(symbol.MetadataName);
                    return;
                }
        }
    }
}
