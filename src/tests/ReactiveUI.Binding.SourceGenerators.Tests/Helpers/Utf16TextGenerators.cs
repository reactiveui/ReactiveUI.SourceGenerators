// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

namespace ReactiveUI.Binding.SourceGenerators.Tests.Helpers;

/// <summary>Generators of text that reaches the characters a generator has to treat with care.</summary>
internal static class Utf16TextGenerators
{
    /// <summary>The longest text the generators draw.</summary>
    private const int MaxLength = 24;

    /// <summary>How often the generator draws a hostile character.</summary>
    private const int HostileWeight = 4;

    /// <summary>How often the generator draws any UTF-16 code unit.</summary>
    private const int AnyCharWeight = 1;

    /// <summary>How often the generator draws a plain letter.</summary>
    private const int LetterWeight = 2;

    /// <summary>The characters that need care in a C# literal: quotes, backslashes, every kind of line break and control character, and lone surrogates.</summary>
    private static readonly char[] Hostile =
    [
        '"', '\\', '\n', '\r', '\t', '\0', '\u0085', '\u2028', '\u2029', '\u007F', '\u001B', '\v', '\f', '\a', '\b',
        '\uD800', '\uDC00', '\uFFFF', '\'', '{', '}', '$', '@', ' ', '/', 'a', 'Z', '0',
    ];

    /// <summary>Gets text drawn from the hostile characters, any UTF-16 code unit, and plain letters.</summary>
    internal static Gen<string> AnyText { get; } =
        Gen.Frequency(
                (HostileWeight, Gen.OneOf(Hostile)),
                (AnyCharWeight, Gen.Char),
                (LetterWeight, Gen.Char['a', 'z']))
            .Array[0, MaxLength]
            .Select(static characters => new string(characters));

    /// <summary>Gets text that holds no character a string literal has to escape.</summary>
    internal static Gen<string> PlainText { get; } =
        Gen.Char['a', 'z'].Array[0, MaxLength].Select(static characters => new string(characters));
}
