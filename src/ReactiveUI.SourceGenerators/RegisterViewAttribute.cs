// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Diagnostics;

namespace ReactiveUI.SourceGenerators;

/// <summary>Registers a view with the view locator and Splat without runtime assembly scanning.</summary>
/// <remarks>
/// From C# 9, when the view locator accepts generated lookups, each assembly registers its views as it loads. Otherwise
/// call the assembly's own <c>RegisterGeneratedViewsFrom{Assembly}</c> extension method on the ReactiveUI builder.
/// The last registration for a view model and contract wins, as in Splat.
/// </remarks>
[Conditional(KeepAttributes.Symbol)]
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
[DebuggerDisplay("RegisterViewAttribute: Contract = {Contract}, IsSingleton = {IsSingleton}")]
public sealed class RegisterViewAttribute : Attribute
{
    /// <summary>Gets or sets the optional view contract.</summary>
    public string? Contract { get; set; }

    /// <summary>Gets or sets a value indicating whether to register the view as a singleton.</summary>
    public bool IsSingleton { get; set; }
}
