// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using ReactiveUI.SourceGenerators.CodeGeneration;
using ReactiveUI.SourceGenerators.Helpers;

namespace ReactiveUI.SourceGenerators.Extensions;

/// <summary>Extension methods for ReactiveUI field and property symbols.</summary>
internal static class FieldSyntaxExtensions
{
    /// <summary>The metadata name of ReactiveUI's observable object base type.</summary>
    private const string ReactiveObjectTypeName = "ReactiveUI.ReactiveObject";

    /// <summary>The metadata name of ReactiveUI's observable object interface.</summary>
    private const string ReactiveObjectInterfaceTypeName = "ReactiveUI.IReactiveObject";

    /// <summary>Provides operations for annotated field symbols.</summary>
    /// <param name="fieldSymbol">The field symbol receiving the extension operation.</param>
    extension(IFieldSymbol fieldSymbol)
    {
        /// <summary>Gets the property name shared with binding extraction and field migration.</summary>
        /// <returns>The generated property name.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal string GetGeneratedPropertyName() => GeneratedMemberNames.Property(fieldSymbol.Name);

        /// <summary>Gets nullability information for a generated property.</summary>
        /// <param name="semanticModel">The semantic model for the current run.</param>
        /// <param name="isReferenceTypeOrUnconstraindTypeParameter">Whether the property type supports nullability.</param>
        /// <param name="includeMemberNotNullOnSetAccessor">Whether MemberNotNullAttribute should be used on the setter.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void GetNullabilityInfo(
            SemanticModel semanticModel,
            out bool isReferenceTypeOrUnconstraindTypeParameter,
            out bool includeMemberNotNullOnSetAccessor) =>
            GetNullabilityInfo(fieldSymbol.Type, semanticModel, out isReferenceTypeOrUnconstraindTypeParameter, out includeMemberNotNullOnSetAccessor);

        /// <summary>Validates the containing type for a given field being annotated.</summary>
        /// <returns>Whether the containing type is valid.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal bool IsTargetTypeValid() => IsTargetTypeValid(fieldSymbol.ContainingType);
    }

    /// <summary>Provides operations for annotated property symbols.</summary>
    /// <param name="propertySymbol">The property symbol receiving the extension operation.</param>
    extension(IPropertySymbol propertySymbol)
    {
        /// <summary>Gets the generated backing-field name for an input property.</summary>
        /// <returns>The generated backing-field name.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal string GetGeneratedFieldName() => GeneratedMemberNames.BackingField(propertySymbol.Name);

        /// <summary>Gets nullability information for a generated property.</summary>
        /// <param name="semanticModel">The semantic model for the current run.</param>
        /// <param name="isReferenceTypeOrUnconstraindTypeParameter">Whether the property type supports nullability.</param>
        /// <param name="includeMemberNotNullOnSetAccessor">Whether MemberNotNullAttribute should be used on the setter.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void GetNullabilityInfo(
            SemanticModel semanticModel,
            out bool isReferenceTypeOrUnconstraindTypeParameter,
            out bool includeMemberNotNullOnSetAccessor) =>
            GetNullabilityInfo(propertySymbol.Type, semanticModel, out isReferenceTypeOrUnconstraindTypeParameter, out includeMemberNotNullOnSetAccessor);

        /// <summary>Validates the containing type for a given property being annotated.</summary>
        /// <returns>Whether the containing type is valid.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal bool IsTargetTypeValid() => IsTargetTypeValid(propertySymbol.ContainingType);
    }

    /// <summary>Determines whether a containing type supports ReactiveUI-generated members.</summary>
    /// <param name="containingType">The type that owns the annotated member.</param>
    /// <returns>Whether the containing type is a supported ReactiveUI observable type.</returns>
    /// <remarks>
    /// The checks run cheapest first and stop at the first that holds. The attribute check comes last: it reads the
    /// attributes of every base type, which makes the compiler bind them.
    /// </remarks>
    private static bool IsTargetTypeValid(INamedTypeSymbol containingType) =>
        containingType.InheritsFromFullyQualifiedMetadataName(ReactiveObjectTypeName)
        || containingType.ImplementsFullyQualifiedMetadataName(ReactiveObjectInterfaceTypeName)
        || containingType.HasOrInheritsAttributeWithFullyQualifiedMetadataName(AttributeDefinitions.ReactiveObjectAttributeType);

    /// <summary>Gets nullability information for a property generated from a type.</summary>
    /// <param name="typeSymbol">The member type to evaluate.</param>
    /// <param name="semanticModel">The semantic model for the current run.</param>
    /// <param name="isReferenceTypeOrUnconstraindTypeParameter">Whether the property type supports nullability.</param>
    /// <param name="includeMemberNotNullOnSetAccessor">Whether MemberNotNullAttribute should be used on the setter.</param>
    private static void GetNullabilityInfo(
        ITypeSymbol typeSymbol,
        SemanticModel semanticModel,
        out bool isReferenceTypeOrUnconstraindTypeParameter,
        out bool includeMemberNotNullOnSetAccessor)
    {
        isReferenceTypeOrUnconstraindTypeParameter = !typeSymbol.IsValueType;
        includeMemberNotNullOnSetAccessor =
            isReferenceTypeOrUnconstraindTypeParameter
            && typeSymbol.NullableAnnotation != NullableAnnotation.Annotated
            && semanticModel.Compilation.HasAccessibleTypeWithMetadataName("System.Diagnostics.CodeAnalysis.MemberNotNullAttribute");
    }
}
