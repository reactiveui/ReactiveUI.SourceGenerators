// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Splat;
using AwardBadgeViewModel = ReactiveUI.Binding.Documentation.SourceGenerators.RegisteredViews.AwardBadgeViewModel;
using BadgeViewModel = ReactiveUI.Binding.Documentation.SourceGenerators.RegisteredViews.BadgeViewModel;
using PrintedBadgeView = ReactiveUI.Binding.Documentation.SourceGenerators.RegisteredViews.PrintedBadgeView;

namespace ReactiveUI.Binding.Documentation.SourceGenerators;

/// <summary>Shows where the views marked with <c>[RegisterView]</c> are found. Nothing has to be called to register them.</summary>
public static class RegisterViewExamples
{
    /// <summary>Finds the views in Splat and in the view locator, then replaces one with a later registration.</summary>
    public static void FindRegisteredViews()
    {
        IViewFor<BadgeViewModel>? badge = AppLocator.Current.GetService<IViewFor<BadgeViewModel>>();
        IViewFor<BadgeViewModel>? compact = AppLocator.Current.GetService<IViewFor<BadgeViewModel>>(RegisteredViews.CompactContract);
        DefaultViewLocator locator = new();

        Console.WriteLine(badge?.GetType().Name);
        Console.WriteLine(compact?.GetType().Name);
        Console.WriteLine(ReferenceEquals(compact, locator.ResolveView(new BadgeViewModel(), RegisteredViews.CompactContract)));

        // A derived view model gets its own view, not the view of its base.
        Console.WriteLine(locator.ResolveView(new AwardBadgeViewModel(), null)?.GetType().Name);

        // The last registration wins.
        AppLocator.CurrentMutable.Register<IViewFor<BadgeViewModel>>(static () => new PrintedBadgeView());

        Console.WriteLine(locator.ResolveView(new BadgeViewModel(), null)?.GetType().Name);

        // Output:
        // BadgeView
        // CompactBadgeView
        // True
        // AwardBadgeView
        // PrintedBadgeView
    }
}
