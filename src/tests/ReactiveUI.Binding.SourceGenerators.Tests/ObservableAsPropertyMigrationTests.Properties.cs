// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using ReactiveUI.Binding.SourceGenerators.Tests.Helpers;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;

namespace ReactiveUI.Binding.SourceGenerators.Tests;

/// <summary>Model checks for migrated observable property declarations.</summary>
public partial class ObservableAsPropertyMigrationTests
{
    /// <summary>The most fields migrated in a generated class.</summary>
    private const int MaxFields = 6;

    /// <summary>The number of workspaces to analyze, rewrite and compile.</summary>
    private const int MigrationTrials = 48;

    /// <summary>Field declarations span nullable and nonnullable references, value types and generic types.</summary>
    private static readonly Gen<(string Prefix, string Stem, string Type, string Initializer)> FieldShapes =
        Gen.Select(
            Gen.OneOf("_", "__", "m_"),
            Gen.OneOf("item", "équipe", "Журнал", "class", "ǆungla"),
            Gen.OneOf(("int", "42"), ("int?", "null"), ("string", "\"ready\""), ("string?", "\"optional\""), ("List<int>", "new List<int>()")))
            .Select(static (prefix, stem, shape) => (prefix, stem, shape.Item1, shape.Item2));

    /// <summary>Fix-all migrates valid fields and leaves declarations that cannot name a property for the user to correct.</summary>
    /// <param name="cancellationToken">Cancels analysis, rewriting and generation.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_FixAll_MigratesOnlyFieldsThatCanNameProperties(CancellationToken cancellationToken) =>
        Gen.Select(
                FieldShapes.Array[1, MaxFields],
                Gen.OneOf("_", "__", "m_"),
                Gen.Char['0', '9'],
                Gen.OneOf("1item", "space name", "two.parts", "@escaped"))
            .SampleAsync(
                (fields, invalidPrefix, digit, invalidPropertyName) =>
                    CheckFieldMigrationAsync(fields, invalidPrefix + digit, invalidPropertyName, cancellationToken),
                iter: MigrationTrials,
                threads: 1);

    /// <summary>Runs the real code fix and generator over a class with both rewritable and nonrewritable fields.</summary>
    /// <param name="fields">The fields to migrate.</param>
    /// <param name="unrewritable">A field whose stem is not an identifier.</param>
    /// <param name="invalidPropertyName">The unsupported name assigned to the observable method's property.</param>
    /// <param name="cancellationToken">Cancels analysis, rewriting and generation.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    /// <exception cref="InvalidOperationException">The fix did not produce the expected model.</exception>
    private static async Task CheckFieldMigrationAsync(
        (string Prefix, string Stem, string Type, string Initializer)[] fields,
        string unrewritable,
        string invalidPropertyName,
        CancellationToken cancellationToken)
    {
        const LanguageVersion Language = LanguageVersion.CSharp13;
        var expected = fields.Select(static (shape, i) => $"{char.ToUpperInvariant(shape.Stem[0])}{shape.Stem[1..]}{i}").ToArray();
        var declarations = fields.Select(static (shape, i) =>
            $"[ObservableAsProperty] private {shape.Type} {shape.Prefix}{shape.Stem}{i} = {shape.Initializer};");
        var source = $$"""
            using System;
            using System.Collections.Generic;
            using ReactiveUI.Binding;

            namespace TestApp;

            public class Model
            {
                {{string.Join("\n    ", declarations)}}
                [ObservableAsProperty] private int {{unrewritable}} = 1;

                [ObservableAsProperty(PropertyName = "{{invalidPropertyName}}")]
                public IObservable<int> Watch() => throw new NotImplementedException();

                [ObservableAsProperty(PropertyName = "")]
                public IObservable<int> EmptyName() => throw new NotImplementedException();

                [ObservableAsProperty(PropertyName = "class")]
                public IObservable<int> ReservedName() => throw new NotImplementedException();
            }
            """;

        var rewritten = await CodeFixRunner.FixAllAsync(source, Language, cancellationToken)
            ?? throw new InvalidOperationException("Fix-all did not migrate any properties.");
        var leftover = await CodeFixRunner.AnalyzeAsync(rewritten, Language, runtime: CodeFixRunner.Runtime.Lean, cancellationToken: cancellationToken);
        var unchanged = leftover.Select(diagnostic => rewritten.Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length));
        await Assert.That(unchanged).IsEquivalentTo([unrewritable, "Watch", "EmptyName", "ReservedName"]);

        var options = TestHelper.ParseOptionsFor(Language);
        var input = TestHelper.CreateCompilation(rewritten, options, false, "MigrationTest", [], cancellationToken);
        var generated = TestHelper.RunGenerator(input, options, null, false, cancellationToken);
        var errors = generated.OutputCompilation.GetDiagnostics(cancellationToken).Where(static d => d.Severity == DiagnosticSeverity.Error);
        await Assert.That(errors).IsEmpty();
        var declared = generated.OutputCompilation.GetTypeByMetadataName("TestApp.Model")
            ?? throw new InvalidOperationException("The rewritten model is missing.");
        foreach (var name in expected)
        {
            await Assert.That(declared.GetMembers(name).OfType<IPropertySymbol>().Count()).IsEqualTo(1);
        }
    }
}
