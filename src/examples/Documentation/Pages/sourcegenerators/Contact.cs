// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;
using ReactiveUI.SourceGenerators;

namespace ReactiveUI.Binding.Documentation.SourceGenerators;

/// <summary>Exposes the same property to ReactiveUI and the JSON generator.</summary>
[IReactiveObject]
[System.Diagnostics.DebuggerDisplay("Contact = {Name}")]
public partial class Contact
{
    /// <summary>Gets or sets the display name stored in the contact's JSON.</summary>
    [Reactive]
    [JsonPropertyName("display_name")]
    public partial string? Name { get; set; }
}
