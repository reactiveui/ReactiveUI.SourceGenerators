// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveUI.Binding.Documentation.SourceGenerators;

/// <summary>Displays the review controls that are specific to a draft.</summary>
[System.Diagnostics.DebuggerDisplay("Draft view = {ViewModel}")]
public sealed class DraftView : IViewFor<ProfileDraft>
{
    /// <inheritdoc/>
    public ProfileDraft? ViewModel { get; set; }

    /// <inheritdoc/>
    object? IViewFor.ViewModel
    {
        get => ViewModel;
        set => ViewModel = (ProfileDraft?)value;
    }
}
