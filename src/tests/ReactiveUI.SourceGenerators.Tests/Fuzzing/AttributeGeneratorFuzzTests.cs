// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveUI.SourceGenerator.Tests.Fuzzing;

/// <summary>Fuzzes every attribute generator together over random programs.</summary>
public class AttributeGeneratorFuzzTests
{
    /// <summary>The language versions the generators' output compiles at.</summary>
    private static readonly LanguageVersion[] SupportedVersions =
        [LanguageVersion.CSharp12, LanguageVersion.CSharp13, LanguageVersion.Latest, LanguageVersion.Preview];

    /// <summary>
    /// The language versions view registration supports: below C# 9 it writes a builder method, from C# 9 a module
    /// initializer.
    /// </summary>
    private static readonly LanguageVersion[] RegisterViewVersions =
    [
        LanguageVersion.CSharp7_3, LanguageVersion.CSharp8, LanguageVersion.CSharp9, LanguageVersion.CSharp10, LanguageVersion.CSharp11,
        LanguageVersion.CSharp12, LanguageVersion.CSharp13, LanguageVersion.Latest, LanguageVersion.Preview,
    ];

    /// <summary>Any mix of attributes, in any namespace and assembly, generates compiling, deterministic, cached output.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task AllGenerators_RandomPrograms_GenerateCompilingStableOutput() =>
        GeneratorFuzzHarness.CheckAsync(AttributeProgramGen.Programs, SupportedVersions);

    /// <summary>Views registered at any language version, in any namespace and assembly, generate compiling output.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task RegisterView_AnyLanguageVersion_GeneratesCompilingStableOutput() =>
        GeneratorFuzzHarness.CheckAsync(AttributeProgramGen.RegisterViewPrograms, RegisterViewVersions);

    /// <summary>Every analyzer, suppressor and code fix handles any mix of correct and misused attributes.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Analyzers_RandomPrograms_NeitherThrowNorBreakSyntax() =>
        AnalyzerFuzzHarness.CheckAsync(AttributeProgramGen.AnalyzerPrograms, SupportedVersions);

    /// <summary>The misuse snippets the analyzer fuzzing mixes in are reported and fixed, so its fix checks run.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Analyzers_MisuseProgram_IsFixed()
    {
        var applied = await AnalyzerFuzzHarness.VerifyAsync(AttributeProgramGen.MisuseProgram, LanguageVersion.Latest);

        await Assert.That(applied).IsGreaterThan(0);
    }
}
