// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.SourceGenerators;

namespace ReactiveUI.Binding.Documentation.SourceGenerators;

/// <summary>Contains the profile card type.</summary>
public static partial class ProfileCards
{
    /// <summary>A nested class that uses <c>[IReactiveObject]</c> to implement change notifications.</summary>
    [IReactiveObject]
    [System.Diagnostics.DebuggerDisplay("ProfileCard: Title = {Title}")]
    public partial class ProfileCard
    {
        /// <summary>The card's title, behind the generated <c>Title</c> property.</summary>
        [Reactive]
        private string _title = "Engineer";
    }
}
