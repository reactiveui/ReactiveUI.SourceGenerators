// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using ReactiveUI.Binding.Reactive;
using ReactiveUI.SourceGenerators;

namespace SGReactiveUI.SourceGenerators.Execute.Nested1;

/// <summary>The view registered once for the whole application under the <c>Shell</c> contract.</summary>
[ExcludeFromCodeCoverage]
[RegisterView<Nested1ViewModel>(Contract = "Shell", IsSingleton = true)]
public sealed class Nested1ShellView : IViewFor<Nested1ViewModel>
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
