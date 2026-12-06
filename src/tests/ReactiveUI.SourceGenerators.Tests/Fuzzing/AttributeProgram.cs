// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveUI.SourceGenerator.Tests.Fuzzing;

/// <summary>One generated program and the assembly it is compiled into.</summary>
/// <param name="AssemblyName">The assembly name, which need not be an identifier.</param>
/// <param name="Source">The program source.</param>
internal sealed record AttributeProgram(string AssemblyName, string Source)
{
    /// <inheritdoc/>
    public override string ToString() => $"assembly '{AssemblyName}':\n{Source}";
}
