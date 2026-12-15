// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ReactiveUI.Binding.SourceGenerators.CodeGeneration;
using ReactiveUI.Binding.SourceGenerators.Models;
using ReactiveUI.Binding.SourceGenerators.Tests.Helpers;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;

namespace ReactiveUI.Binding.SourceGenerators.Tests.CodeGeneration;

/// <summary>Property-based tests for <see cref="InterceptorEmitter"/>.</summary>
public partial class InterceptorEmitterTests
{
    /// <summary>The attribute name a generated method carries to claim a call site.</summary>
    private const string ClaimingAttribute = "global::System.Runtime.CompilerServices.InterceptsLocation";

    /// <summary>The most call sites one test generates.</summary>
    private const int MaxCallSites = 12;

    /// <summary>The highest version number a generated call site carries.</summary>
    private const int MaxVersion = 99;

    /// <summary>The longest data string a generated call site carries.</summary>
    private const int MaxDataLength = 20;

    /// <summary>How often a described call site is drawn.</summary>
    private const int DescribedWeight = 4;

    /// <summary>Generates a call site the compiler described, or one it declined to describe.</summary>
    private static readonly Gen<InterceptorLocation> Locations =
        Gen.Frequency(
            (DescribedWeight, Gen.OneOf("AB+/=", "xyz", "0123", "q").Select(static data => new InterceptorLocation(1, data))),
            (1, Gen.Const(new InterceptorLocation(1, null))),
            (1, Gen.Const(new InterceptorLocation(1, string.Empty))));

    /// <summary>Generates the suffix naming the body a call site reaches.</summary>
    private static readonly Gen<string> Suffixes = Gen.OneOf("A", "B", "C", "D");

    /// <summary>The declaration is added exactly once when the source applies the attribute, and never otherwise.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_AppendAttributeDeclaration_AddsOneDeclarationOnlyWhenTheAttributeIsApplied() =>
        Gen.Select(
            Gen.OneOf("class A { }", "InterceptsLocation", "x"),
            Gen.OneOf("(1, \"a\")", "[", " ", "("),
            Gen.Bool).SampleAsync(static async (body, tail, applied) =>
        {
            var source = applied ? $"{body}\n{ClaimingAttribute}{tail}" : $"{body}\n{ClaimingAttribute}";
            var expected = source.Contains($"{ClaimingAttribute}(", StringComparison.Ordinal);
            var result = InterceptorEmitter.AppendAttributeDeclaration(source);

            if (expected)
            {
                await Assert.That(result).IsEqualTo($"{source}\n{InterceptorEmitter.BuildAttributeDeclaration()}");
                await Assert.That(result.Split("file sealed class InterceptsLocationAttribute").Length - 1).IsEqualTo(1);
            }
            else
            {
                await Assert.That(result).IsSameReferenceAs(source);
            }
        });

    /// <summary>The attribute written for a call site carries its version and data, whatever the data holds.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_AppendAttribute_WritesTheVersionAndDataOfTheCallSite() =>
        Gen.Select(Gen.Int[1, MaxVersion], Gen.Char['A', 'z'].Array[1, MaxDataLength].Select(static c => new string(c))).SampleAsync(static async (version, data) =>
        {
            var writer = new SourceWriter();
            InterceptorEmitter.AppendAttribute(writer, new(version, data));

            await Assert.That(writer.ToString().TrimEnd('\r', '\n')).IsEqualTo($"[{ClaimingAttribute}({version}, \"{data}\")]");
        });

    /// <summary>Grouping call sites matches a dictionary model: undescribed sites are dropped and order within a body is kept.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_GroupCallSites_MatchesAModelAndKeepsOrder() =>
        Gen.Select(Locations, Suffixes).Array[0, MaxCallSites].SampleAsync(static async sites =>
        {
            Dictionary<string, List<int>> model = [with(StringComparer.Ordinal)];
            for (var i = 0; i < sites.Length; i++)
            {
                if (string.IsNullOrEmpty(sites[i].Item1.Data))
                {
                    continue;
                }

                var suffix = sites[i].Item2;
                _ = model.TryAdd(suffix, []);
                model[suffix].Add(i);
            }

            var indices = Enumerable.Range(0, sites.Length).ToArray();
            var actual = InterceptorEmitter.GroupCallSites(indices, i => sites[i].Item1, i => sites[i].Item2);

            await Assert.That(actual.Count).IsEqualTo(model.Count);
            foreach (var entry in model)
            {
                await Assert.That(actual[entry.Key]).IsEquivalentTo(entry.Value);
            }
        });

    /// <summary>Every claim written for a group carries one attribute per call site and opens the method.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_AppendClaimingMethodOpen_WritesOneAttributePerCallSite() =>
        Locations.Array[0, MaxCallSites].SampleAsync(static async sites =>
        {
            var writer = new SourceWriter();
            InterceptorEmitter.AppendClaimingMethodOpen(writer, [.. sites], static site => site, "void M_", "S");
            var text = writer.ToString();

            await Assert.That(text.Split(ClaimingAttribute).Length - 1).IsEqualTo(sites.Length);
            await Assert.That(text).Contains("void M_S(");
        });

    /// <summary>Checks that only interchangeable overloads remain when interceptors are unavailable.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task ClaimableBy_GeneratedCallSites_FiltersGenericSitesOnlyWithoutInterceptors() =>
        Gen.Select(Gen.Bool, Gen.Bool.Array[0, MaxCallSites]).SampleAsync(static async (interceptors, sites) =>
        {
            var expected = sites.Where(generic => interceptors || !generic).ToArray();
            var features = ModelFactory.CreateLanguageFeatures(new LanguageFeaturesOptions { SupportsInterceptors = interceptors });
            var actual = InterceptorEmitter.ClaimableBy(sites, static generic => new GenericResult(generic ? 1 : 0, 0), features);

            await Assert.That(actual.SequenceEqual(expected)).IsTrue();
            await Assert.That(ReferenceEquals(actual, sites)).IsEqualTo(sites.Length == expected.Length);
        });

    /// <summary>Checks the count and position of the emitted generic type parameters.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task AppendTypeParameterList_RandomArity_UsesResultAtItsOrdinal() =>
        Gen.Int[1, MaxCallSites].SelectMany(static arity => Gen.Select(Gen.Const(arity), Gen.Int[0, arity - 1]))
            .SampleAsync(static async (arity, ordinal) =>
            {
                var writer = new SourceWriter();
                InterceptorEmitter.AppendTypeParameterList(writer, new(arity, ordinal));
                var method = (MethodDeclarationSyntax?)SyntaxFactory.ParseMemberDeclaration($"static void Method{writer}() {{ }}");
                var parameters = method?.TypeParameterList;
                var expected = Enumerable.Range(0, arity).Select(index => index == ordinal ? GenericResult.TypeParameterName : $"__T{index}");

                await Assert.That(method?.ContainsDiagnostics).IsFalse();
                await Assert.That(parameters?.Parameters.Select(static parameter => parameter.Identifier.ValueText).SequenceEqual(expected)).IsTrue();
            });
}
