// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ReactiveUI.Binding.SourceGenerators.Models;

/// <summary>The command and control selectors of one <c>BindCommand</c> call and the property paths read from them.</summary>
/// <param name="CommandArgument">The selector naming the command on the view model.</param>
/// <param name="ControlArgument">The selector naming the control on the view.</param>
/// <param name="CommandPath">The property path to the command.</param>
/// <param name="ControlPath">The property path to the control.</param>
/// <remarks>Lives only while one call site is read; it never enters the generator pipeline.</remarks>
internal readonly record struct BindCommandPaths(
    ExpressionSyntax CommandArgument,
    ExpressionSyntax ControlArgument,
    PropertyPathSegment[] CommandPath,
    PropertyPathSegment[] ControlPath);
