// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveUI.Binding.SourceGenerators.Tests.Helpers;

/// <summary>The values <see cref="ModelFactory.CreateObservablePropertyInfo(ObservablePropertyOptions)"/> builds a property's facts from.</summary>
internal sealed record ObservablePropertyOptions
{
    /// <summary>Gets the property name.</summary>
    public string PropertyName { get; init; } = "Name";

    /// <summary>Gets the fully qualified property type.</summary>
    public string PropertyTypeFullName { get; init; } = ModelFactory.StringTypeName;

    /// <summary>Gets a value indicating whether the property has a public getter.</summary>
    public bool HasPublicGetter { get; init; } = true;

    /// <summary>Gets a value indicating whether the property is an indexer.</summary>
    public bool IsIndexer { get; init; }

    /// <summary>Gets a value indicating whether the property is a dependency property.</summary>
    public bool IsDependencyProperty { get; init; }

    /// <summary>Gets a value indicating whether the declaring type declares a companion change event.</summary>
    public bool HasChangeEvent { get; init; }
}
