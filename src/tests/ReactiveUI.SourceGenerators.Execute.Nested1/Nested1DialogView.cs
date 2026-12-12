// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using ReactiveUI.Binding.Reactive;
using ReactiveUI.SourceGenerators;

namespace SGReactiveUI.SourceGenerators.Execute.Nested1;

/// <summary>The view registered under the <c>Dialog</c> contract.</summary>
[ExcludeFromCodeCoverage]
[RegisterView(Contract = "Dialog")]
public sealed class Nested1DialogView : IViewFor<Nested1ViewModel>
{
    /// <inheritdoc/>
    public Nested1ViewModel? ViewModel { get; set; }

    /// <inheritdoc/>
    object? IViewFor.ViewModel
    {
        get => ViewModel;
        set => ViewModel = (Nested1ViewModel?)value;
    }
}
