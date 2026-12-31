// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveUI.SourceGenerators.Models;

/// <summary>Describes one view the generated view dispatch can answer with.</summary>
/// <param name="ViewTypeName">The fully qualified view type name.</param>
/// <param name="ViewModelTypeName">The fully qualified view model type name.</param>
/// <param name="Contract">The optional view contract, or <see langword="null"/> for the default contract.</param>
/// <param name="IsSingleton">Whether to register the view as a singleton.</param>
internal sealed record RegisteredViewInfo(
    string ViewTypeName,
    string ViewModelTypeName,
    string? Contract,
    bool IsSingleton)
{
    /// <summary>Gets the number of less specific classes and interfaces assignable from the view model.</summary>
    public int Specificity { get; init; }

    /// <summary>
    /// Gets a value indicating whether the view has no <c>[RegisterView]</c>. Such a view is dispatched only so that a
    /// marked view of a base view model does not answer for it, and it is not registered in the service locator.
    /// </summary>
    public bool IsUnmarked { get; init; }

    /// <summary>Gets a value indicating whether the dispatch can construct the view.</summary>
    public bool CanConstruct { get; init; } = true;

    /// <summary>Gets a value indicating whether <c>[IViewFor&lt;T&gt;]</c> declares the view, so it may not implement <c>IViewFor</c>.</summary>
    public bool IsDeclaredByAttribute { get; init; }
}
