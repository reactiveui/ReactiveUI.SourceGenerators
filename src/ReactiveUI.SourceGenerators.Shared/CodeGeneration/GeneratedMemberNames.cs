// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis.CSharp;

namespace ReactiveUI.SourceGenerators.CodeGeneration;

/// <summary>Names generated members identically in declarations, bindings and code fixes.</summary>
internal static class GeneratedMemberNames
{
    /// <summary>The prefix stripped before capitalising a member name.</summary>
    private const string MemberPrefix = "m_";

    /// <summary>The suffix removed from a method the command awaits.</summary>
    private const string AsyncSuffix = "Async";

    /// <summary>The suffix of the default command name.</summary>
    private const string CommandSuffix = "Command";

    /// <summary>Escapes reserved identifiers, including the contextual keyword inside property accessors.</summary>
    /// <param name="name">The unescaped symbol name.</param>
    /// <returns>An identifier that refers to the declared member.</returns>
    internal static string Escape(string name) =>
        name == "field" || SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None ? $"@{name}" : name;

    /// <summary>Gets the property introduced by a field annotation.</summary>
    /// <param name="name">The field name.</param>
    /// <returns>The original name when stripping the prefix would leave no valid identifier.</returns>
    internal static string Property(string name)
    {
        var stem = StripPrefix(name.AsSpan());
        return stem.IsEmpty || !SyntaxFacts.IsIdentifierStartCharacter(stem[0])
            ? name
            : new PooledStringBuilder(stem.Length)
                .Append(char.ToUpper(stem[0], CultureInfo.InvariantCulture)).Append(stem.Slice(1)).ToStringAndReturn();
    }

    /// <summary>Gets the default command name for a method.</summary>
    /// <param name="name">The declared method name.</param>
    /// <param name="isAsync">Whether the command awaits the method's result.</param>
    /// <returns>The capitalised stem with the command suffix.</returns>
    internal static string Command(string name, bool isAsync)
    {
        var stem = StripPrefix(name.AsSpan());
        if (isAsync && stem.EndsWith(AsyncSuffix.AsSpan(), StringComparison.Ordinal))
        {
            stem = stem.Slice(0, stem.Length - AsyncSuffix.Length);
        }

        if (stem.IsEmpty || !SyntaxFacts.IsIdentifierStartCharacter(stem[0]))
        {
            stem = name.AsSpan();
        }

        return new PooledStringBuilder(stem.Length + CommandSuffix.Length)
            .Append(char.ToUpper(stem[0], CultureInfo.InvariantCulture)).Append(stem.Slice(1)).Append(CommandSuffix).ToStringAndReturn();
    }

    /// <summary>Gets the private field name corresponding to a property.</summary>
    /// <param name="name">The property name, including any command name override.</param>
    /// <returns>The camel-cased name with a leading underscore.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static string BackingField(ReadOnlySpan<char> name) =>
        new PooledStringBuilder(name.Length + 1)
            .Append('_').Append(char.ToLower(name[0], CultureInfo.InvariantCulture)).Append(name.Slice(1)).ToStringAndReturn();

    /// <summary>Strips a single member prefix or all leading underscores.</summary>
    /// <param name="name">The original identifier.</param>
    /// <returns>The part of the name after the prefix.</returns>
    private static ReadOnlySpan<char> StripPrefix(ReadOnlySpan<char> name) =>
        name.StartsWith(MemberPrefix.AsSpan(), StringComparison.Ordinal) ? name.Slice(MemberPrefix.Length) : name.TrimStart('_');
}
