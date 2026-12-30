// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

extern alias RoslynSourceGenerator;

using System.Runtime.CompilerServices;
using ReactiveUI.SourceGenerators.Extensions;
using ReactiveUI.SourceGenerators.Models;
using ReactiveCommandSignature = RoslynSourceGenerator::ReactiveUI.SourceGenerators.CodeGeneration.ReactiveCommandSignature;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Checks how the attribute generators name and classify types.</summary>
public sealed class ITypeSymbolExtensionsTests
{
    /// <summary>The metadata name of a nested type.</summary>
    private const string NestedName = "Outer.Inner.Named+Nested";

    /// <summary>The metadata name of a type in a namespace.</summary>
    private const string NamedName = "Outer.Inner.Named";

    /// <summary>Types in the global namespace, in a namespace, nested, and a method's type parameter.</summary>
    private const string NamingSource = """
        public class Top { public void Method<TMethod>(TMethod value) { } }
        namespace Outer.Inner { public class Named { public class Nested { } } }
        """;

    /// <summary>Types that mention an observable in each place a display name could spell it.</summary>
    private const string ObservableSource = """
        using System;
        using System.Collections.Generic;
        public class Wrapper<T> { public class Inner { } }
        public class Values : IObservable<int> { public IDisposable Subscribe(IObserver<int> observer) => null!; }
        public unsafe class Shapes<TParameter>
        {
            public IObservable<int> Stream;
            public Values Concrete;
            public IObservable<int>[] Array;
            public int* Pointer;
            public TParameter Parameter;
            public Wrapper<IObservable<int>>.Inner Nested;
            public List<IObservable<int>> Argument;
            public List<int> Unrelated;
        }
        """;

    /// <summary>Scheduler-like interfaces in namespaces that miss the real one at each segment.</summary>
    private const string SchedulerSource = """
        public interface ISequencer { }
        namespace Concurrency { public interface ISequencer { } }
        namespace Wrong { public interface ISequencer { } }
        namespace Other.Concurrency { public interface ISequencer { } }
        namespace Other.Primitives.Concurrency { public interface ISequencer { } }
        namespace Deep.ReactiveUI.Primitives.Concurrency { public interface ISequencer { } }
        namespace ReactiveUI.Primitives.Concurrency { public interface ISequencer { } public class Outer { public interface ISequencer { } } public interface ISequencer<T> { } }
        """;

    /// <summary>A name matches the start of the type's metadata name, and a shorter name matches its prefix.</summary>
    /// <param name="typeName">The metadata name of the type to look up.</param>
    /// <param name="name">The name to compare with.</param>
    /// <param name="matches">Whether the names match.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    [Arguments("Top", "Top", true)]
    [Arguments("Top", "Other", false)]
    [Arguments(NamedName, NamedName, true)]
    [Arguments(NestedName, NestedName, true)]
    [Arguments(NestedName, NamedName, true)]
    [Arguments(NestedName, "Outer.Inner.Named.Nested", false)]
    [Arguments(NamedName, "Outer.Inner+Named", false)]
    [Arguments(NamedName, "Outer.Other.Named", false)]
    [Arguments(NamedName, "Outer.Inner.NamedLonger", false)]
    public async Task HasFullyQualifiedMetadataName_ComparesEachSegment(string typeName, string name, bool matches)
    {
        var type = Compile(NamingSource).GetTypeByMetadataName(typeName)!;

        await Assert.That(type.HasFullyQualifiedMetadataName(name)).IsEqualTo(matches);
    }

    /// <summary>A type's metadata name joins namespaces with dots and containing types with a plus.</summary>
    /// <param name="typeName">The metadata name of the type to look up, which is also the expected name.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    [Arguments("Top")]
    [Arguments(NamedName)]
    [Arguments(NestedName)]
    public async Task GetFullyQualifiedMetadataName_JoinsContainers(string typeName)
    {
        var type = Compile(NamingSource).GetTypeByMetadataName(typeName)!;

        await Assert.That(type.GetFullyQualifiedMetadataName()).IsEqualTo(typeName);
    }

    /// <summary>A method's type parameter is named on its own, because a method does not prefix the name.</summary>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task MethodTypeParameter_IsNamedOnItsOwn()
    {
        var method = (IMethodSymbol)Compile(NamingSource).GetTypeByMetadataName("Top")!.GetMembers("Method")[0];
        var parameter = method.TypeParameters[0];

        await Assert.That(parameter.GetFullyQualifiedMetadataName()).IsEqualTo("TMethod");
        await Assert.That(parameter.HasFullyQualifiedMetadataName("TMethod")).IsTrue();
    }

    /// <summary>Only the returned stream itself supplies the result type of an observable command.</summary>
    /// <param name="field">The field whose type is classified.</param>
    /// <param name="observable">Whether the type implements the observable interface.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    [Arguments("Stream", true)]
    [Arguments("Concrete", true)]
    [Arguments("Array", false)]
    [Arguments("Pointer", false)]
    [Arguments("Parameter", false)]
    [Arguments("Nested", false)]
    [Arguments("Argument", false)]
    [Arguments("Unrelated", false)]
    public async Task ObservableTypeRecognizesOnlyStreams(string field, bool observable)
    {
        var shapes = Compile(ObservableSource).GetTypeByMetadataName("Shapes`1")!;
        var type = ((IFieldSymbol)shapes.GetMembers(field)[0]).Type;

        await Assert.That(ReactiveCommandSignature.ObservableType(type) is not null).IsEqualTo(observable);
    }

    /// <summary>Only a non-generic, top-level <c>ReactiveUI.Primitives.Concurrency.ISequencer</c> is the scheduler.</summary>
    /// <param name="typeName">The metadata name of the interface.</param>
    /// <param name="scheduler">Whether it is the scheduler.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    [Arguments("ISequencer", false)]
    [Arguments("Concurrency.ISequencer", false)]
    [Arguments("Wrong.ISequencer", false)]
    [Arguments("Other.Concurrency.ISequencer", false)]
    [Arguments("Other.Primitives.Concurrency.ISequencer", false)]
    [Arguments("Deep.ReactiveUI.Primitives.Concurrency.ISequencer", false)]
    [Arguments("ReactiveUI.Primitives.Concurrency.Outer+ISequencer", false)]
    [Arguments("ReactiveUI.Primitives.Concurrency.ISequencer`1", false)]
    [Arguments("ReactiveUI.Primitives.Concurrency.ISequencer", true)]
    public async Task IsSchedulerType_MatchesEveryNamespaceSegment(string typeName, bool scheduler)
    {
        var type = Compile(SchedulerSource).GetTypeByMetadataName(typeName)!;

        await Assert.That(type.IsSchedulerType(ReactiveUiApi.Primitives)).IsEqualTo(scheduler);
    }

    /// <summary>Compiles a source with unsafe code allowed.</summary>
    /// <param name="source">The source.</param>
    /// <returns>The compilation.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static CSharpCompilation Compile(string source) =>
        CSharpCompilation.Create(
            nameof(ITypeSymbolExtensionsTests),
            [CSharpSyntaxTree.ParseText(source)],
            TestCompilationReferences.CreateDefault(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary).WithAllowUnsafe(true));
}
