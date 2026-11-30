// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using Microsoft.CodeAnalysis.CSharp;
using ReactiveUI.Binding.Analyzer.Analyzers;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;

namespace ReactiveUI.Binding.Analyzer.Tests;

/// <summary>Model checks for analyzer syntax unwrapping and generated method names.</summary>
public class AnalyzerHelpersTests
{
    /// <summary>The deepest generated expression.</summary>
    private const int MaxDepth = 24;

    /// <summary>Names supported by the binding generator, excluding reflection-based overloads.</summary>
    private static readonly string[] ApiNames =
    [
        "WhenChanged", "WhenChanging", "WhenAny", "WhenAnyValue", "WhenAnyObservable", "BindOneWay", "BindTwoWay",
        "OneWayBind", "Bind", "BindTo", "BindCommand", "BindInteraction", "InvokeCommand", "ToProperty",
    ];

    /// <summary>Every generated combination of wrappers unwraps to the same inner expression, exactly once.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_SkipNullForgivingAndParentheses_IsIdempotent() =>
        Gen.Select(Gen.OneOf("x.Member", "x?.Member", "Get()", "null", "x + 1"), Gen.Bool.Array[0, MaxDepth])
            .SampleAsync(static async (text, wrappers) =>
            {
                var expression = SyntaxFactory.ParseExpression(text);
                foreach (var parentheses in wrappers)
                {
                    expression = parentheses
                        ? SyntaxFactory.ParenthesizedExpression(expression)
                        : SyntaxFactory.PostfixUnaryExpression(SyntaxKind.SuppressNullableWarningExpression, expression);
                }

                var inner = AnalyzerHelpers.SkipNullForgivingAndParentheses(expression);
                await Assert.That(inner.ToString()).IsEqualTo(text);
                await Assert.That(AnalyzerHelpers.SkipNullForgivingAndParentheses(inner)).IsSameReferenceAs(inner);
            });

    /// <summary>Only exact, case-sensitive API names are recognized, not their unsafe counterparts or names containing them.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_IsGeneratedApiName_MatchesOnlyExactNames() =>
        Gen.Select(Gen.OneOf(ApiNames), Gen.OneOf(string.Empty, "Unsafe", "Async", "Extra"))
            .SampleAsync(static async (api, suffix) =>
            {
                await Assert.That(AnalyzerHelpers.IsGeneratedApiName(api)).IsTrue();
                await Assert.That(AnalyzerHelpers.IsGeneratedApiName(api + suffix)).IsEqualTo(suffix.Length == 0);
                await Assert.That(AnalyzerHelpers.IsGeneratedApiName(api.ToLowerInvariant())).IsFalse();
            });

    /// <summary>Only unwrapped lambda expressions count as inline selectors.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_IsInlineLambda_MatchesLambdaSyntax() =>
        Gen.Select(Gen.OneOf("x => x.Value", "(x) => x.Value", "delegate { }", "x.Value", "GetSelector()"), Gen.Bool)
            .SampleAsync(static async (text, wrapped) =>
            {
                var expression = SyntaxFactory.ParseExpression(text);
                if (wrapped)
                {
                    expression = SyntaxFactory.ParenthesizedExpression(expression);
                }

                await Assert.That(AnalyzerHelpers.IsInlineLambda(expression))
                    .IsEqualTo(!wrapped && text.Contains("=>", StringComparison.Ordinal));
            });
}
