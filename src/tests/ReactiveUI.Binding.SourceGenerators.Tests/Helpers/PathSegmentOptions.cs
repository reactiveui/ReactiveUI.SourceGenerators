// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Binding.SourceGenerators.Models;

namespace ReactiveUI.Binding.SourceGenerators.Tests.Helpers;

/// <summary>The values <see cref="ModelFactory.CreatePropertyPathSegment(PathSegmentOptions)"/> builds a segment from.</summary>
internal sealed record PathSegmentOptions
{
    /// <summary>Gets the property name.</summary>
    public string Name { get; init; } = "Name";

    /// <summary>Gets the fully qualified property type.</summary>
    public string Type { get; init; } = ModelFactory.StringTypeName;

    /// <summary>Gets the fully qualified declaring type.</summary>
    public string DeclaringType { get; init; } = ModelFactory.MyViewModelTypeName;

    /// <summary>Gets a value indicating whether the property type is a reference type (controls nullable selector annotation).</summary>
    public bool IsReferenceType { get; init; } = true;

    /// <summary>Gets how the declaring type notifies, when the scenario turns on it.</summary>
    public ClassBindingInfo? DeclaringTypeInfo { get; init; }
}
