// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using ReactiveUI.Binding.Reactive;
using ReactiveUI.SourceGenerators;

namespace SGReactiveUI.SourceGenerators.Execute.Nested2;

/// <summary>The view registered under the <c>Dialog</c> contract, the contract the referenced assembly also uses.</summary>
[ExcludeFromCodeCoverage]
[RegisterView(Contract = "Dialog")]
public sealed class Nested2DialogView : IViewFor<Nested2ViewModel>
{
    /// <inheritdoc/>
    public Nested2ViewModel? ViewModel { get; set; }

    /// <inheritdoc/>
    object? IViewFor.ViewModel
    {
        get => ViewModel;
        set => ViewModel = (Nested2ViewModel?)value;
    }
}
