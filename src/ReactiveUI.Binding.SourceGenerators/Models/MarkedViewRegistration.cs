// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveUI.Binding.SourceGenerators.Models;

/// <summary>What one <c>[RegisterView]</c> on a view asks for.</summary>
/// <param name="ViewModelFullyQualifiedName">The fully qualified view model type.</param>
/// <param name="Contract">The contract, or <see langword="null"/> for none.</param>
/// <param name="IsSingleton">Whether one instance is kept.</param>
/// <param name="Specificity">The number of less specific classes and interfaces assignable from the view model.</param>
/// <param name="ViewImplementsInterface">Whether the view's source implements <c>IViewFor&lt;T&gt;</c> of this view model.</param>
internal sealed record MarkedViewRegistration(
    string ViewModelFullyQualifiedName,
    string? Contract,
    bool IsSingleton,
    int Specificity,
    bool ViewImplementsInterface);
