// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.SourceGenerators.Extensions;
using CultureInfo = System.Globalization.CultureInfo;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Property-based tests for the member names <see cref="FieldSyntaxExtensions"/> derives.</summary>
public sealed partial class FieldSyntaxExtensionTests
{
    /// <summary>The longest generated name body.</summary>
    private const int MaxBodyLength = 6;

    /// <summary>The member-style prefix the naming rule strips.</summary>
    private const string MemberPrefix = "m_";

    /// <summary>The prefixes a field can carry in front of the part that names its property.</summary>
    private static readonly string[] Prefixes = [string.Empty, "_", "__", "m_", "m_m_", "_m_", "___"];

    /// <summary>The characters a generated name body is made of: letters of several scripts and cases, digits and underscores.</summary>
    private static readonly char[] BodyCharacters = ['a', 'z', 'Q', 'x', '1', '9', '_', 'é', 'ß', 'ǆ', 'ǅ', 'İ', 'ı', 'Ж'];

    /// <summary>Generates a field name that is a valid C# identifier but not a keyword, however little is left after the prefix.</summary>
    private static readonly Gen<string> FieldNames =
        Gen.Select(Gen.OneOf(Prefixes), Gen.OneOf(BodyCharacters).Array[0, MaxBodyLength])
            .Select(static (prefix, body) => $"{prefix}{new string(body)}")
            .Where(static name => SyntaxFacts.IsValidIdentifier(name) && SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None);

    /// <summary>Generates a property name that starts with an upper-case letter.</summary>
    private static readonly Gen<string> PropertyNames =
        Gen.Select(Gen.Char['A', 'Z'], Gen.OneOf(BodyCharacters).Array[0, MaxBodyLength])
            .Select(static (first, body) => $"{first}{new string(body)}");

    /// <summary>Whatever identifier a field has, naming its property never throws and the result is the model's name, or the field's own name when nothing usable is left.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_GetGeneratedPropertyName_MatchesTheModelAndNeverThrows() =>
        FieldNames.SampleAsync(static async name =>
        {
            var field = GetFieldSymbol($"namespace T; public class C {{ private int {name}; }}", name);
            var actual = string.Empty;

            await Assert.That(() => actual = field.GetGeneratedPropertyName()).ThrowsNothing();
            await Assert.That(actual).IsEqualTo(ModelPropertyName(name));
            await Assert.That(SyntaxFacts.IsValidIdentifier(actual)).IsTrue();
        });

    /// <summary>A property name that starts upper-case comes back from the field name built from it.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_GeneratedFieldName_RoundTripsToThePropertyName() =>
        PropertyNames.SampleAsync(static async name =>
        {
            var property = GetPropertySymbol($"namespace T; public class C {{ public int {name} {{ get; set; }} }}", name);
            var fieldName = property.GetGeneratedFieldName();
            var field = GetFieldSymbol($"namespace T; public class C {{ private int {fieldName}; }}", fieldName);

            await Assert.That(fieldName[0]).IsEqualTo('_');
            await Assert.That(field.GetGeneratedPropertyName()).IsEqualTo(name);
        });

    /// <summary>Names the property a field produces, as the naming rule is written: strip <c>m_</c> or every leading underscore, then upper-case the first character.</summary>
    /// <param name="fieldName">The field's name.</param>
    /// <returns>The property name, or the field's name when nothing that can start an identifier is left.</returns>
    private static string ModelPropertyName(string fieldName)
    {
        var rest = fieldName.StartsWith(MemberPrefix, StringComparison.Ordinal) ? fieldName[MemberPrefix.Length..] : fieldName.TrimStart('_');
        return rest.Length == 0 || !SyntaxFacts.IsIdentifierStartCharacter(rest[0])
            ? fieldName
            : $"{char.ToUpper(rest[0], CultureInfo.InvariantCulture)}{rest[1..]}";
    }
}
