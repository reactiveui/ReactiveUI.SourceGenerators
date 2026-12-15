// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;

namespace ReactiveUI.SourceGenerators.CodeFixers.Extensions;

/// <summary>Extension methods for property symbols.</summary>
internal static class FieldSyntaxExtensions
{
    /// <summary>Extension methods for <see cref="IPropertySymbol"/> instances.</summary>
    /// <param name="propertySymbol">The property symbol to extend.</param>
    extension(IPropertySymbol propertySymbol)
    {
        /// <summary>Validates the containing type for a given property being annotated.</summary>
        /// <returns>Whether or not the containing type is valid.</returns>
        internal bool IsTargetTypeValid()
        {
            var isObservableObject = propertySymbol.ContainingType.InheritsFromFullyQualifiedMetadataName("ReactiveUI.ReactiveObject");
            var isIObservableObject = propertySymbol.ContainingType.ImplementsFullyQualifiedMetadataName("ReactiveUI.IReactiveObject");
            var hasObservableObjectAttribute = propertySymbol.ContainingType.HasOrInheritsAttributeWithFullyQualifiedMetadataName("ReactiveUI.SourceGenerators.IReactiveObjectAttribute");

            return isIObservableObject || isObservableObject || hasObservableObjectAttribute;
        }
    }
}
