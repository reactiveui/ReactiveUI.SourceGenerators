// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;

namespace ReactiveUI.SourceGenerators.Helpers;

/// <summary>The metadata names of the attributes the generators read, and names the generated code uses.</summary>
/// <remarks>
/// The attributes are public types in the ReactiveUI.SourceGenerators assembly. The generators never
/// declare a type in a consumer, so no two assemblies that share internals can each hold a copy.
/// </remarks>
internal static class AttributeDefinitions
{
    /// <summary>The name of the ReactiveUI assembly.</summary>
    public const string ReactiveUI = "ReactiveUI";

    /// <summary>The metadata name of <c>[IReactiveObject]</c>.</summary>
    public const string ReactiveObjectAttributeType = "ReactiveUI.SourceGenerators.IReactiveObjectAttribute";

    /// <summary>The metadata name of <c>[ReactiveCommand]</c>.</summary>
    public const string ReactiveCommandAttributeType = $"ReactiveUI.SourceGenerators.{CommandName}";

    /// <summary>The metadata name of <c>[Reactive]</c>.</summary>
    public const string ReactiveAttributeType = $"ReactiveUI.SourceGenerators.{ReactiveName}";

    /// <summary>The metadata name of <c>[IViewFor("...")]</c>.</summary>
    public const string IViewForAttributeType = "ReactiveUI.SourceGenerators.IViewForAttribute";

    /// <summary>The metadata name of <c>[IViewFor&lt;T&gt;]</c>.</summary>
    public const string IViewForGenericAttributeType = "ReactiveUI.SourceGenerators.IViewForAttribute`1";

    /// <summary>The metadata name of <c>[ViewModelControlHost]</c>.</summary>
    public const string ViewModelControlHostAttributeType = "ReactiveUI.SourceGenerators.WinForms.ViewModelControlHostAttribute";

    /// <summary>The metadata name of <c>[RoutedControlHost]</c>.</summary>
    public const string RoutedControlHostAttributeType = "ReactiveUI.SourceGenerators.WinForms.RoutedControlHostAttribute";

    /// <summary>The metadata name of <c>[BindableDerivedList]</c>.</summary>
    public const string BindableDerivedListAttributeType = "ReactiveUI.SourceGenerators.BindableDerivedListAttribute";

    /// <summary>The metadata name of <c>[ReactiveCollection]</c>.</summary>
    public const string ReactiveCollectionAttributeType = "ReactiveUI.SourceGenerators.ReactiveCollectionAttribute";

    /// <summary>The metadata name of <c>[RegisterView]</c>.</summary>
    public const string RegisterViewAttributeType = "ReactiveUI.SourceGenerators.RegisterViewAttribute";

    /// <summary>The metadata name of <c>[RegisterView&lt;T&gt;]</c>.</summary>
    public const string RegisterViewGenericAttributeType = "ReactiveUI.SourceGenerators.RegisterViewAttribute`1";

    /// <summary>The metadata name of <c>[AutoPersist]</c>.</summary>
    public const string AutoPersistAttributeType = "ReactiveUI.SourceGenerators.AutoPersistAttribute";

    /// <summary>The metadata name of <c>[ReactiveValidation]</c>.</summary>
    public const string ReactiveValidationAttributeType = "ReactiveUI.SourceGenerators.ReactiveValidationAttribute";

    /// <summary>The metadata name of <c>[WireUpControls]</c>.</summary>
    public const string WireUpControlsAttributeType = "ReactiveUI.SourceGenerators.Android.WireUpControlsAttribute";

    /// <summary>The metadata name of <c>[WireUpResource]</c>.</summary>
    public const string WireUpResourceAttributeType = "ReactiveUI.SourceGenerators.Android.WireUpResourceAttribute";

    /// <summary>The metadata name of <c>[IgnoreResource]</c>.</summary>
    public const string IgnoreResourceAttributeType = "ReactiveUI.SourceGenerators.Android.IgnoreResourceAttribute";

    /// <summary>The attribute that excludes a generated control host from code coverage.</summary>
    public const string ExcludeFromCodeCoverage = "[global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]";

    /// <summary>The unqualified name of the command attribute.</summary>
    internal const string CommandName = "ReactiveCommandAttribute";

    /// <summary>The unqualified name of the property attribute.</summary>
    internal const string ReactiveName = "ReactiveAttribute";

    /// <summary>Checks an attribute's exact namespace without formatting a symbol for each candidate.</summary>
    /// <param name="type">The attribute class.</param>
    /// <param name="name">The expected unqualified metadata name.</param>
    /// <returns>Whether this is a top-level attribute of the generator package.</returns>
    internal static bool IsGeneratorAttribute(INamedTypeSymbol type, string name) =>
        type.MetadataName == name && type.ContainingSymbol is INamespaceSymbol
        {
            Name: "SourceGenerators",
            ContainingNamespace: { Name: ReactiveUI, ContainingNamespace.IsGlobalNamespace: true },
        };
}
