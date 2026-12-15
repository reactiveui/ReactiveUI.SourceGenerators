// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Binding.SourceGenerators.Models;

namespace ReactiveUI.Binding.SourceGenerators.Tests.Helpers;

/// <summary>The values <see cref="ModelFactory.CreateInvocationInfo(InvocationOptions)"/> builds a single-property <c>WhenChanged</c> call from.</summary>
internal sealed record InvocationOptions
{
    /// <summary>Gets the caller file path.</summary>
    public string CallerFilePath { get; init; } = "/src/ViewModels/MyViewModel.cs";

    /// <summary>Gets the caller line number.</summary>
    public int CallerLineNumber { get; init; } = 42;

    /// <summary>Gets the fully qualified source type.</summary>
    public string SourceTypeFullName { get; init; } = ModelFactory.MyViewModelTypeName;

    /// <summary>Gets the property paths, or null for a single <c>Name</c> path.</summary>
    public EquatableArray<EquatableArray<PropertyPathSegment>>? PropertyPaths { get; init; }

    /// <summary>Gets the fully qualified return type.</summary>
    public string ReturnTypeFullName { get; init; } = ModelFactory.StringTypeName;

    /// <summary>Gets a value indicating whether this is a before-change observation.</summary>
    public bool IsBeforeChange { get; init; }

    /// <summary>Gets a value indicating whether a selector is present.</summary>
    public bool HasSelector { get; init; }

    /// <summary>Gets the method name.</summary>
    public string MethodName { get; init; } = "WhenChanged";

    /// <summary>Gets the expression texts, or null for <c>x =&gt; x.Name</c>.</summary>
    public EquatableArray<string>? ExpressionTexts { get; init; }
}
