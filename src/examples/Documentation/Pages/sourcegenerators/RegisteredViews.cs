// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.SourceGenerators;

namespace ReactiveUI.Binding.Documentation.SourceGenerators;

/// <summary>The view models and views that <c>[RegisterView]</c> registers.</summary>
public static class RegisteredViews
{
    /// <summary>The contract of the compact badge.</summary>
    internal const string CompactContract = "compact";

    /// <summary>Describes a badge.</summary>
    public class BadgeViewModel : ReactiveObject;

    /// <summary>Describes a badge given as an award.</summary>
    public sealed class AwardBadgeViewModel : BadgeViewModel;

    /// <summary>The default badge view, a new one for each request.</summary>
    [RegisterView]
    [System.Diagnostics.DebuggerDisplay("Badge view = {ViewModel}")]
    public sealed class BadgeView : IViewFor<BadgeViewModel>
    {
        /// <inheritdoc/>
        public BadgeViewModel? ViewModel { get; set; }

        /// <inheritdoc/>
        object? IViewFor.ViewModel
        {
            get => ViewModel;
            set => ViewModel = (BadgeViewModel?)value;
        }
    }

    /// <summary>The award badge view. The view locator finds it without <c>[RegisterView]</c>.</summary>
    [System.Diagnostics.DebuggerDisplay("Award badge view = {ViewModel}")]
    public sealed class AwardBadgeView : IViewFor<AwardBadgeViewModel>
    {
        /// <inheritdoc/>
        public AwardBadgeViewModel? ViewModel { get; set; }

        /// <inheritdoc/>
        object? IViewFor.ViewModel
        {
            get => ViewModel;
            set => ViewModel = (AwardBadgeViewModel?)value;
        }
    }

    /// <summary>A compact badge view, created once and registered under a contract.</summary>
    /// <remarks><c>[ExcludeFromViewRegistration]</c> keeps it from also being listed without the contract.</remarks>
    [ExcludeFromViewRegistration]
    [RegisterView<BadgeViewModel>(Contract = CompactContract, IsSingleton = true)]
    [System.Diagnostics.DebuggerDisplay("Compact badge view = {ViewModel}")]
    public sealed class CompactBadgeView : IViewFor<BadgeViewModel>
    {
        /// <inheritdoc/>
        public BadgeViewModel? ViewModel { get; set; }

        /// <inheritdoc/>
        object? IViewFor.ViewModel
        {
            get => ViewModel;
            set => ViewModel = (BadgeViewModel?)value;
        }
    }

    /// <summary>A badge view the application registers itself.</summary>
    [ExcludeFromViewRegistration]
    [System.Diagnostics.DebuggerDisplay("Printed badge view = {ViewModel}")]
    public sealed class PrintedBadgeView : IViewFor<BadgeViewModel>
    {
        /// <inheritdoc/>
        public BadgeViewModel? ViewModel { get; set; }

        /// <inheritdoc/>
        object? IViewFor.ViewModel
        {
            get => ViewModel;
            set => ViewModel = (BadgeViewModel?)value;
        }
    }
}
