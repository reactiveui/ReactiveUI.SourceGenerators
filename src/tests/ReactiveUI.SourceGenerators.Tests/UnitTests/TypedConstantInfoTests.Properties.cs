// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ReactiveUI.SourceGenerators.Helpers;
using CultureInfo = System.Globalization.CultureInfo;
using StringBuilder = System.Text.StringBuilder;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Property-based tests for <see cref="TypedConstantInfo"/> and <see cref="AttributeInfo"/>.</summary>
public sealed partial class TypedConstantInfoTests
{
    /// <summary>The most elements a generated array holds.</summary>
    private const int MaxItems = 6;

    /// <summary>The longest generated string.</summary>
    private const int MaxTextLength = 12;

    /// <summary>The attribute and the types its arguments name.</summary>
    private const string ProbeSource = """
        using System;

        public enum Choice : sbyte { Low = -100, High = 100 }

        public enum Wide : ulong { Zero = 0, Max = 18446744073709551615 }

        [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
        public sealed class ProbeAttribute : Attribute
        {
            public ProbeAttribute(string text, double number, long whole, Choice choice, Type type, int[] items, object boxed, Wide wide, float single, char letter, ulong unsigned) { }

            public string Name { get; set; }

            public Choice Pick { get; set; }

            public ulong Big { get; set; }

            public int[] Numbers { get; set; }

            public object Any { get; set; }
        }
        """;

    /// <summary>The type arguments of <c>typeof</c> the generated attributes use.</summary>
    private static readonly string[] TypeNames =
        ["int", "string[]", "System.Collections.Generic.List<>", "Choice", "System.Collections.Generic.Dictionary<string, int[]>"];

    /// <summary>Values an <c>object</c> argument can hold.</summary>
    private static readonly string[] BoxedValues = ["null", "\"s\"", "7", "2.5", "true", "typeof(int)", "Choice.High", "7L", "1.5F", "'c'", "(byte)3", "(Wide)5"];

    /// <summary>Generates the kind of a constant.</summary>
    private static readonly Gen<TypedConstantInfo.ConstantKind> Kinds = Gen.Enum<TypedConstantInfo.ConstantKind>();

    /// <summary>Generates the text of an expression, from a pool small enough that equal texts are common.</summary>
    private static readonly Gen<string> Texts = Gen.OneOf("a", "b");

    /// <summary>Generates any UTF-16 string, lone surrogates and line separators included.</summary>
    private static readonly Gen<string> AnyText = Gen.Char.Array[0, MaxTextLength].Select(static characters => new string(characters));

    /// <summary>Generates a double from any bit pattern.</summary>
    private static readonly Gen<double> AnyDouble = Gen.Long.Select(BitConverter.Int64BitsToDouble);

    /// <summary>Generates a float from any bit pattern.</summary>
    private static readonly Gen<float> AnySingle = Gen.Int.Select(BitConverter.Int32BitsToSingle);

    /// <summary>Every primitive number, written as a literal, compiles as an initializer of its own type and evaluates to the same value.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Property_OfNumber_EvaluatesToTheSameValue()
    {
        await EvaluatesToTheSameValue(Gen.Byte);
        await EvaluatesToTheSameValue(Gen.SByte);
        await EvaluatesToTheSameValue(Gen.Short);
        await EvaluatesToTheSameValue(Gen.UShort);
        await EvaluatesToTheSameValue(Gen.Int);
        await EvaluatesToTheSameValue(Gen.UInt);
        await EvaluatesToTheSameValue(Gen.Long);
        await EvaluatesToTheSameValue(Gen.ULong);
        await EvaluatesToTheSameValue(Gen.Char);
        await EvaluatesToTheSameValue(AnySingle);
        await EvaluatesToTheSameValue(AnyDouble);
    }

    /// <summary>Checks all non-finite constants explicitly rather than relying on a random bit pattern.</summary>
    /// <param name="value">The non-finite value.</param>
    /// <param name="singlePrecision">Whether to check a float rather than a double.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(double.NaN, false)]
    [Arguments(double.PositiveInfinity, false)]
    [Arguments(double.NegativeInfinity, false)]
    [Arguments(double.NaN, true)]
    [Arguments(double.PositiveInfinity, true)]
    [Arguments(double.NegativeInfinity, true)]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task OfNumber_NonFiniteValue_RoundTrips(double value, bool singlePrecision) =>
        singlePrecision ? CheckNumber((float)value) : CheckNumber(value);

    /// <summary>A string constant parses as one literal whose value is the original text.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_OfString_ParsesBackToTheSameText() =>
        AnyText.SampleAsync(static async text =>
        {
            var expression = SyntaxFactory.ParseExpression(TypedConstantInfo.OfString(text).Expression);

            await Assert.That(expression.GetDiagnostics().Any()).IsFalse();
            await Assert.That(expression.FullSpan.Length).IsEqualTo(TypedConstantInfo.OfString(text).Expression.Length);
            await Assert.That(((LiteralExpressionSyntax)expression).Token.ValueText).IsEqualTo(text);
        });

    /// <summary>An enum constant of any underlying type, negative values included, compiles as a cast and evaluates to the value.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Property_OfEnum_EvaluatesToTheUnderlyingValue()
    {
        await EnumEvaluates("sbyte", Gen.SByte.Select(static value => (object)value));
        await EnumEvaluates("byte", Gen.Byte.Select(static value => (object)value));
        await EnumEvaluates("short", Gen.Short.Select(static value => (object)value));
        await EnumEvaluates("ushort", Gen.UShort.Select(static value => (object)value));
        await EnumEvaluates("int", Gen.Int.Select(static value => (object)value));
        await EnumEvaluates("uint", Gen.UInt.Select(static value => (object)value));
        await EnumEvaluates("long", Gen.Long.Select(static value => (object)value));
        await EnumEvaluates("ulong", Gen.ULong.Select(static value => (object)value));
    }

    /// <summary>An array keeps its element count and order, and parses as one array creation.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_OfArray_KeepsCountAndOrder() =>
        Gen.Int.Array[0, MaxItems].SampleAsync(static async values =>
        {
            var items = values.Select(TypedConstantInfo.OfNumber).ToArray();
            var array = TypedConstantInfo.OfArray("int", items);
            var expression = SyntaxFactory.ParseExpression(array.Expression);

            await Assert.That(expression.GetDiagnostics().Any()).IsFalse();
            await Assert.That(expression.IsKind(SyntaxKind.ArrayCreationExpression)).IsTrue();
            var written = ((ArrayCreationExpressionSyntax)expression).Initializer!.Expressions.Select(static e => e.ToString());
            await Assert.That(written.ToArray()).IsEquivalentTo(items.Select(static item => item.Expression).ToArray());
            await Assert.That(Compile($"class C {{ static readonly int[] V = {array.Expression}; }}").GetDiagnostics().Any(static d => d.Severity == DiagnosticSeverity.Error)).IsFalse();
        });

    /// <summary>Two infos are equal exactly when their kind and expression are, and equal infos hash alike.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_Equality_FollowsKindAndExpression() =>
        Gen.Select(Kinds, Texts, Kinds, Texts).SampleAsync(static async (leftKind, leftText, rightKind, rightText) =>
        {
            var left = new TypedConstantInfo(leftKind, leftText);
            var right = new TypedConstantInfo(rightKind, rightText);
            var expected = leftKind == rightKind && leftText == rightText;

            await Assert.That(left.Equals(right)).IsEqualTo(expected);
            await Assert.That(left == right).IsEqualTo(expected);
            if (expected)
            {
                await Assert.That(left.GetHashCode()).IsEqualTo(right.GetHashCode());
            }
        });

    /// <summary>An attribute with random constructor and named arguments, copied through the model and applied again, carries the same constants.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_AttributeRoundTrip_KeepsEveryConstant() =>
        Gen.Select(
                Gen.Select(AnyText.Null(), AnyDouble, Gen.Long, Gen.OneOf("Choice.Low", "Choice.High", "(Choice)0", "(Choice)(-5)"), Gen.OneOf(TypeNames)),
                Gen.Select(Gen.Int.Array[0, MaxItems].Null(), Gen.OneOf(BoxedValues), Gen.ULong, AnySingle, Gen.Char, Gen.ULong),
                Gen.Select(AnyText.Null(), Gen.OneOf("Choice.Low", "Choice.High"), Gen.ULong, Gen.Int.Array[0, MaxItems].Null(), Gen.OneOf(BoxedValues), Gen.Int[0, MaxItems]))
            .SampleAsync(static async (required, rest, named) =>
            {
                var arguments = new List<string>
                {
                    Quote(required.Item1),
                    DoubleSource(required.Item2),
                    $"{required.Item3}L",
                    required.Item4,
                    $"typeof({required.Item5})",
                    ArraySource(rest.Item1),
                    rest.Item2,
                    $"(Wide){rest.Item3}UL",
                    SingleSource(rest.Item4),
                    CharSource(rest.Item5),
                    $"{rest.Item6}UL",
                };
                var namedSource = new List<string>
                {
                    $"Name = {Quote(named.Item1)}",
                    $"Pick = {named.Item2}",
                    $"Big = {named.Item3}UL",
                    $"Numbers = {ArraySource(named.Item4)}",
                    $"Any = {named.Item5}",
                };
                var take = named.Item6;
                var attribute = $"[Probe({string.Join(", ", arguments)}, {string.Join(", ", namedSource.Take(take))})]".Replace(", )", ")", StringComparison.Ordinal);

                var first = Compile($"{ProbeSource}\n{attribute}\npublic class Target {{ }}");
                var firstErrors = first.GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();
                await Assert.That(firstErrors.Length).IsEqualTo(0);

                var original = first.GetTypeByMetadataName("Target")!.GetAttributes()[0];
                var rewritten = AttributeInfo.Create(original).ToString();
                var second = Compile($"{ProbeSource}\n{rewritten}\npublic class Target {{ }}");
                var secondErrors = second.GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();
                await Assert.That(secondErrors.Length).IsEqualTo(0);

                var again = second.GetTypeByMetadataName("Target")!.GetAttributes()[0];
                await Assert.That(DescribeAll(again)).IsEqualTo(DescribeAll(original));
            });

    /// <summary>Checks that a generated number compiles as an initializer of its own type and evaluates to the same value.</summary>
    /// <typeparam name="T">The primitive type.</typeparam>
    /// <param name="generator">The values to try.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task EvaluatesToTheSameValue<T>(Gen<T> generator)
        where T : unmanaged, IEquatable<T> => generator.SampleAsync(CheckNumber);

    /// <summary>Compiles a generated numeric constant and checks its type and value.</summary>
    /// <typeparam name="T">The primitive type.</typeparam>
    /// <param name="value">The value to round-trip.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    private static async Task CheckNumber<T>(T value)
        where T : unmanaged, IEquatable<T>
    {
        var keyword = ((object)value) switch
        {
            byte => "byte",
            sbyte => "sbyte",
            short => "short",
            ushort => "ushort",
            int => "int",
            uint => "uint",
            long => "long",
            ulong => "ulong",
            char => "char",
            float => "float",
            _ => "double",
        };
        var expression = TypedConstantInfo.OfNumber(value).Expression;
        var compilation = Compile($"class C {{ public const {keyword} V = {expression}; }}");
        var field = (IFieldSymbol)compilation.GetTypeByMetadataName("C")!.GetMembers("V")[0];

        await Assert.That(compilation.GetDiagnostics().Any(static d => d.Severity == DiagnosticSeverity.Error)).IsFalse();
        await Assert.That(Same(value, field.ConstantValue)).IsTrue();
    }

    /// <summary>Checks that an enum constant of one underlying type evaluates to the value.</summary>
    /// <param name="underlying">The underlying type keyword.</param>
    /// <param name="generator">The values to try.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Task EnumEvaluates(string underlying, Gen<object> generator) =>
        Gen.Select(Gen.Const(underlying), generator).SampleAsync(static async (underlying, value) =>
        {
            var expression = TypedConstantInfo.OfEnum("global::E", value).Expression;
            var compilation = Compile($"enum E : {underlying} {{ A }} class C {{ public const E V = {expression}; }}");
            var field = (IFieldSymbol)compilation.GetTypeByMetadataName("C")!.GetMembers("V")[0];

            await Assert.That(compilation.GetDiagnostics().Any(static d => d.Severity == DiagnosticSeverity.Error)).IsFalse();
            await Assert.That(Convert.ToString(field.ConstantValue, CultureInfo.InvariantCulture)).IsEqualTo(Convert.ToString(value, CultureInfo.InvariantCulture));
        });

    /// <summary>Compiles source into a library.</summary>
    /// <param name="source">The source.</param>
    /// <returns>The compilation.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static CSharpCompilation Compile(string source) =>
        CSharpCompilation.Create(
            "Probe",
            [CSharpSyntaxTree.ParseText(source, CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp13))],
            TestCompilationReferences.CreateDefault(),
            new(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));

    /// <summary>Compares a value to the constant the compiler evaluated, bit for bit for floating-point numbers and by value otherwise.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="expected">The value.</param>
    /// <param name="actual">The evaluated constant.</param>
    /// <returns><see langword="true"/> when they are the same.</returns>
    private static bool Same<T>(T expected, object? actual) =>
        (expected, actual) switch
        {
            (double left, double right) => double.IsNaN(left) ? double.IsNaN(right) : BitConverter.DoubleToInt64Bits(left) == BitConverter.DoubleToInt64Bits(right),
            (float left, float right) => float.IsNaN(left) ? float.IsNaN(right) : BitConverter.SingleToInt32Bits(left) == BitConverter.SingleToInt32Bits(right),
            _ => Equals(expected, actual),
        };

    /// <summary>Writes a string as a literal using only unicode escapes, so the original source does not depend on the code under test.</summary>
    /// <param name="text">The text, or null.</param>
    /// <returns>The literal, or <c>null</c>.</returns>
    private static string Quote(string? text)
    {
        if (text is null)
        {
            return "null";
        }

        var builder = new StringBuilder("\"");
        foreach (var character in text)
        {
            _ = builder.Append("\\u").Append(((int)character).ToString("X4", CultureInfo.InvariantCulture));
        }

        return builder.Append('"').ToString();
    }

    /// <summary>Writes a character as a literal using a unicode escape.</summary>
    /// <param name="character">The character.</param>
    /// <returns>The literal.</returns>
    private static string CharSource(char character) => $"'\\u{(int)character:X4}'";

    /// <summary>Writes a double as constant source.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The source.</returns>
    private static string DoubleSource(double value) =>
        value switch
        {
            double.NaN => "double.NaN",
            double.PositiveInfinity => "double.PositiveInfinity",
            double.NegativeInfinity => "double.NegativeInfinity",
            _ => $"({value.ToString("R", CultureInfo.InvariantCulture)}D)",
        };

    /// <summary>Writes a float as constant source.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The source.</returns>
    private static string SingleSource(float value) =>
        value switch
        {
            float.NaN => "float.NaN",
            float.PositiveInfinity => "float.PositiveInfinity",
            float.NegativeInfinity => "float.NegativeInfinity",
            _ => $"({value.ToString("R", CultureInfo.InvariantCulture)}F)",
        };

    /// <summary>Writes an optional integer array as constant source.</summary>
    /// <param name="values">The values, or null.</param>
    /// <returns>The source.</returns>
    private static string ArraySource(int[]? values) =>
        values is null ? "null" : $"new int[] {{ {string.Join(", ", values.Select(static value => $"({value})"))} }}";

    /// <summary>Describes every constant an attribute carries.</summary>
    /// <param name="attribute">The attribute.</param>
    /// <returns>A text that is equal for equal constants.</returns>
    private static string DescribeAll(AttributeData attribute) =>
        $"{string.Join(";", attribute.ConstructorArguments.Select(Describe))}|{string.Join(";", attribute.NamedArguments.Select(static pair => $"{pair.Key}={Describe(pair.Value)}"))}";

    /// <summary>Describes one constant by its kind, type and value, comparing floating-point numbers by bits.</summary>
    /// <param name="constant">The constant.</param>
    /// <returns>The description.</returns>
    private static string Describe(TypedConstant constant) =>
        constant switch
        {
            { IsNull: true } => $"null:{constant.Type?.ToDisplayString()}",
            { Kind: TypedConstantKind.Array } => $"[{string.Join(",", constant.Values.Select(Describe))}]",
            { Kind: TypedConstantKind.Type } => $"type:{((ITypeSymbol)constant.Value!).ToDisplayString()}",
            { Value: double number } => $"{constant.Type}:{BitConverter.DoubleToInt64Bits(number)}",
            { Value: float number } => $"{constant.Type}:{BitConverter.SingleToInt32Bits(number)}",
            _ => $"{constant.Type}:{Convert.ToString(constant.Value, CultureInfo.InvariantCulture)}",
        };
}
