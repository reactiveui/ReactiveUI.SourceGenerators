// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Binding.SourceGenerators.Models;

namespace ReactiveUI.Binding.SourceGenerators.Tests.Helpers;

/// <summary>The values <see cref="ModelFactory.CreateBindingInvocationInfo(BindingInvocationOptions)"/> builds a binding call from.</summary>
internal sealed record BindingInvocationOptions
{
    /// <summary>Gets the caller file path.</summary>
    public string CallerFilePath { get; init; } = ModelFactory.MyViewFilePath;

    /// <summary>Gets the caller line number.</summary>
    public int CallerLineNumber { get; init; } = 50;

    /// <summary>Gets the fully qualified source type.</summary>
    public string SourceTypeFullName { get; init; } = ModelFactory.MyViewModelTypeName;

    /// <summary>Gets the source property path, or null for a single <c>Name</c> property.</summary>
    public EquatableArray<PropertyPathSegment>? SourcePropertyPath { get; init; }

    /// <summary>Gets the fully qualified target type.</summary>
    public string TargetTypeFullName { get; init; } = ModelFactory.MyViewTypeName;

    /// <summary>Gets the target property path, or null for a single <c>Text</c> property.</summary>
    public EquatableArray<PropertyPathSegment>? TargetPropertyPath { get; init; }

    /// <summary>Gets the source property type.</summary>
    public string SourcePropertyTypeFullName { get; init; } = ModelFactory.StringTypeName;

    /// <summary>Gets the target property type.</summary>
    public string TargetPropertyTypeFullName { get; init; } = ModelFactory.StringTypeName;

    /// <summary>Gets a value indicating whether there is a conversion.</summary>
    public bool HasConversion { get; init; }

    /// <summary>Gets a value indicating whether there is a scheduler.</summary>
    public bool HasScheduler { get; init; }

    /// <summary>Gets a value indicating whether this is a two-way binding.</summary>
    public bool IsTwoWay { get; init; }

    /// <summary>Gets the method name.</summary>
    public string MethodName { get; init; } = "BindOneWay";

    /// <summary>Gets the source expression text.</summary>
    public string SourceExpressionText { get; init; } = "x => x.Name";

    /// <summary>Gets the target expression text.</summary>
    public string TargetExpressionText { get; init; } = "x => x.Text";

    /// <summary>Gets a value indicating whether a converter override is present.</summary>
    public bool HasConverterOverride { get; init; }
}
