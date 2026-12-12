// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveUI.SourceGenerators.Models;

/// <summary>Describes how one assembly's <c>[RegisterView]</c> views are registered, and the names that keep them its own.</summary>
/// <param name="Integration">The ReactiveUI API the compilation references.</param>
/// <param name="RegistersOnModuleLoad">
/// Whether a module initializer hands the views to the view locator, so nothing has to be called. Otherwise the
/// assembly gets a builder extension method named after it.
/// </param>
/// <param name="SupportsNullable">Whether the language version parses <c>#nullable</c> (C# 8 and later).</param>
/// <param name="AssemblyNamespace">The assembly name as namespace segments, for the module initializer's namespace.</param>
/// <param name="AssemblyIdentifier">The assembly name as one identifier, for the builder extension method's name.</param>
internal readonly record struct RegisterViewTarget(
    ReactiveUiIntegration Integration,
    bool RegistersOnModuleLoad,
    bool SupportsNullable,
    string AssemblyNamespace,
    string AssemblyIdentifier);
