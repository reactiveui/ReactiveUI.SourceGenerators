// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Tests compile-time persistence metadata generation for <c>[AutoPersist]</c>.</summary>
public sealed class AutoPersistGeneratorTests
{
    /// <summary>Tracks both ways of forwarding a data member across partial declarations.</summary>
    /// <param name="token">Cancels compilation when the test ends.</param>
    /// <returns>The asynchronous assertions.</returns>
    [Test]
    public async Task IncludesDataMembersOnGeneratedProperties(CancellationToken token)
    {
        const string source = """
            using System.Runtime.Serialization;
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;

            [DataContract]
            public class Location : ReactiveObject
            {
                [DataMember] public int House { get; set; }
            }

            [AutoPersist]
            public partial class Address : Location
            {
                [Reactive, DataMember] private int _street;
                [Reactive, DataMember] public partial int City { get; set; }
                [DataMember] public int Region { get; set; }
                [DataMember] private int _hidden;
                [Reactive] private int _temporary;
                [field: Reactive] public int Computed { get; set; }
                [field: Reactive, DataMember] public int Rank { get; set; }
            }
            """;
        const string otherPart = """
            using ReactiveUI.SourceGenerators;
            using Persist = System.Runtime.Serialization.DataMemberAttribute;

            public partial class Address
            {
                [Reactive]
                [property: System.Obsolete, Persist(Name = "countryCode")]
                private int m_country;

                [Reactive]
                [property: System.Obsolete]
                private int _cache;
            }
            """;

        var (generated, errors) = RunGenerator(token, source, otherPart);

        await Assert.That(errors).IsEmpty();
        await Assert.That(generated!).Contains("\"Street\",");
        await Assert.That(generated!).Contains("\"City\",");
        await Assert.That(generated!).Contains("\"Region\",");
        await Assert.That(generated!).Contains("\"Country\",");
        await Assert.That(generated!).DoesNotContain("\"House\"");
        await Assert.That(generated!).DoesNotContain("\"Temporary\"");
        await Assert.That(generated!).DoesNotContain("\"Hidden\"");
        await Assert.That(generated!).DoesNotContain("\"Cache\"");
        await Assert.That(generated!).DoesNotContain("BackingField");
    }

    /// <summary>Verifies <c>AutoPersistMetadata</c> captures <c>[DataContract]</c> and <c>[DataMember]</c> properties without reflection.</summary>
    /// <param name="token">Cancels compilation when the test ends.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task GeneratesAutoPersistMetadataForDataContractClass(CancellationToken token)
    {
        const string source = """
            using System.Runtime.Serialization;
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;

            namespace TestNs;

            [DataContract]
            [AutoPersist]
            public partial class AppState : ReactiveObject
            {
                [DataMember]
                public string Title { get; set; } = string.Empty;

                [DataMember]
                public int Count { get; set; }

                public string Ephemeral { get; set; } = string.Empty;
            }
            """;

        var (generatedSource, errors) = RunGenerator(token, source);

        await Assert.That(generatedSource).IsNotNull();
        await Assert.That(errors).IsEmpty();
        await Assert.That(generatedSource!).Contains("public static global::ReactiveUI.AutoPersistHelperMixins.AutoPersistMetadata AutoPersistMetadata { get; } =");
        await Assert.That(generatedSource!).Contains(
            "new global::ReactiveUI.AutoPersistHelperMixins.AutoPersistMetadata("
            + "true, new global::System.Collections.Generic.HashSet<string>(global::System.StringComparer.Ordinal)");
        await Assert.That(generatedSource!).Contains("\"Title\",");
        await Assert.That(generatedSource!).Contains("\"Count\",");
        await Assert.That(generatedSource!).DoesNotContain("\"Ephemeral\"");
    }

    /// <summary>Verifies a <c>[DataContract]</c> on a base class counts for the derived class.</summary>
    /// <param name="token">Cancels compilation when the test ends.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task DataContractOnBaseClassCounts(CancellationToken token)
    {
        const string source = """
            using System.Runtime.Serialization;
            using ReactiveUI;
            using ReactiveUI.SourceGenerators;

            namespace TestNs;

            [DataContract]
            public class StateBase : ReactiveObject { }

            [AutoPersist]
            public partial class AppState : StateBase
            {
                [DataMember]
                public string Title { get; set; } = string.Empty;
            }
            """;

        var (generatedSource, errors) = RunGenerator(token, source);

        await Assert.That(errors).IsEmpty();
        await Assert.That(generatedSource!).Contains("AutoPersistMetadata(true, ");
        await Assert.That(generatedSource!).Contains("\"Title\",");
    }

    /// <summary>Verifies a class with no data contract or data members, and an unresolved attribute, gets empty metadata.</summary>
    /// <param name="token">Cancels compilation when the test ends.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ClassWithoutDataContractGetsEmptyMetadata(CancellationToken token)
    {
        const string source = """
            using ReactiveUI.SourceGenerators;

            namespace TestNs;

            [AutoPersist]
            public partial class AppState
            {
                [Unknown]
                public string Title { get; set; } = string.Empty;
            }
            """;

        var (generatedSource, _) = RunGenerator(token, source);

        await Assert.That(generatedSource!).Contains(
            "AutoPersistMetadata(false, new global::System.Collections.Generic.HashSet<string>(global::System.StringComparer.Ordinal));");
    }

    /// <summary>Verifies non-partial classes marked with <c>[AutoPersist]</c> are ignored.</summary>
    /// <param name="token">Cancels compilation when the test ends.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task IgnoresNonPartialClass(CancellationToken token)
    {
        const string source = """
            using System.Runtime.Serialization;
            using ReactiveUI.SourceGenerators;

            namespace TestNs;

            [DataContract]
            [AutoPersist]
            public sealed class NonPartialState
            {
                [DataMember]
                public string Title { get; set; } = string.Empty;
            }
            """;

        var (generatedSource, errors) = RunGenerator(token, source);

        await Assert.That(generatedSource).IsNull();
        await Assert.That(errors).IsEmpty();
    }

    /// <summary>Runs <see cref="AutoPersistGenerator"/> against the given source.</summary>
    /// <param name="token">Cancels parsing, generation and diagnostics.</param>
    /// <param name="sources">The partial declarations, one per source file.</param>
    /// <returns>The generated source text (or null) and any error diagnostics.</returns>
    private static (string? GeneratedSource, ImmutableArray<Diagnostic> Errors) RunGenerator(CancellationToken token, params string[] sources)
    {
        var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp13);
        var compilation = CSharpCompilation.Create(
            "AutoPersistTest",
            sources.Select(source => CSharpSyntaxTree.ParseText(source, parseOptions, cancellationToken: token)),
            TestCompilationReferences.CreatePortableDefault(),
            new(OutputKind.DynamicallyLinkedLibrary));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new AutoPersistGenerator().AsSourceGenerator(), new ReactiveGenerator().AsSourceGenerator()],
            parseOptions: parseOptions);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out _, token);

        var runResult = driver.GetRunResult();
        string? generated = null;
        foreach (var tree in runResult.GeneratedTrees)
        {
            if (tree.FilePath.EndsWith(".AutoPersist.g.cs", StringComparison.Ordinal))
            {
                generated = tree.ToString();
            }
        }

        var errors = outputCompilation.GetDiagnostics(token)
            .Where(static d => d.Severity == DiagnosticSeverity.Error)
            .ToImmutableArray();

        return (generated, errors);
    }
}
