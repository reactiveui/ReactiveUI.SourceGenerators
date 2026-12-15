// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Diagnostics;

namespace ReactiveUI.SourceGenerators.Android;

/// <summary>Marks a property to be wired by the compile-time <see cref="WireUpControlsAttribute"/> generator, optionally overriding the Android resource name.</summary>
[Conditional(KeepAttributes.Symbol)]
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = false)]
[DebuggerDisplay("WireUpResourceAttribute: ResourceNameOverride = {ResourceNameOverride}")]
public sealed class WireUpResourceAttribute : Attribute
{
    /// <summary>Initializes a new instance of the <see cref="WireUpResourceAttribute"/> class that wires the <c>Resource.Id</c> member named after the property.</summary>
    public WireUpResourceAttribute()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="WireUpResourceAttribute"/> class.</summary>
    /// <param name="resourceNameOverride">The <c>Resource.Id</c> member name, or null for the property name.</param>
    public WireUpResourceAttribute(string? resourceNameOverride) => ResourceNameOverride = resourceNameOverride;

    /// <summary>Gets the optional Android <c>Resource.Id</c> member name override.</summary>
    public string? ResourceNameOverride { get; }
}
