// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using ReactiveUI.SourceGenerators.Extensions;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Checks whether a type is accessible when its name is declared in more than one place.</summary>
public sealed class CompilationExtensionsTests
{
    /// <summary>The type name every case declares.</summary>
    private const string TypeName = "N.T";

    /// <summary>The consumer's assembly name, which a friend assembly names.</summary>
    private const string Consumer = "Consumer";

    /// <summary>A public type.</summary>
    private const string PublicType = "namespace N { public class T { } }";

    /// <summary>An internal type.</summary>
    private const string InternalType = "namespace N { internal class T { } }";

    /// <summary>An internal type in an assembly that names the consumer as a friend.</summary>
    private const string FriendType = "[assembly: System.Runtime.CompilerServices.InternalsVisibleTo(\"Consumer\")] namespace N { internal class T { } }";

    /// <summary>A type declared in source and in a reference is found in source.</summary>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task DeclaredInSourceAndAReference_IsAccessible() =>
        await Assert.That(Consume(PublicType, Library("A", PublicType)).HasAccessibleTypeWithMetadataName(TypeName)).IsTrue();

    /// <summary>An internal type one reference declares is accessible only when that reference names the consumer a friend.</summary>
    /// <param name="library">The reference's source.</param>
    /// <param name="accessible">Whether the consumer can reach the type.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    [Arguments(InternalType, false)]
    [Arguments(FriendType, true)]
    public async Task InternalTypeInOneReference_NeedsFriendAccess(string library, bool accessible) =>
        await Assert.That(Consume(string.Empty, Library("A", library)).HasAccessibleTypeWithMetadataName(TypeName)).IsEqualTo(accessible);

    /// <summary>A private nested type is never accessible, whether one reference or two declare it.</summary>
    /// <param name="twoReferences">Whether two references declare the type.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task PrivateNestedType_IsNotAccessible(bool twoReferences)
    {
        const string source = "namespace N { public class O { private class T { } } }";
        var compilation = twoReferences
            ? Consume(string.Empty, Library("A", source), Library("B", source))
            : Consume(string.Empty, Library("A", source));

        await Assert.That(compilation.HasAccessibleTypeWithMetadataName("N.O+T")).IsFalse();
    }

    /// <summary>A type two references declare is accessible when either reference makes it so.</summary>
    /// <param name="first">The first reference's source.</param>
    /// <param name="second">The second reference's source.</param>
    /// <param name="accessible">Whether the consumer can reach the type.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    [Arguments(PublicType, PublicType, true)]
    [Arguments(InternalType, FriendType, true)]
    [Arguments(InternalType, InternalType, false)]
    public async Task DeclaredInTwoReferences_IsAccessibleThroughEither(string first, string second, bool accessible) =>
        await Assert.That(Consume(string.Empty, Library("A", first), Library("B", second)).HasAccessibleTypeWithMetadataName(TypeName)).IsEqualTo(accessible);

    /// <summary>Compiles a library.</summary>
    /// <param name="name">The library's assembly name.</param>
    /// <param name="source">The library's source.</param>
    /// <returns>A reference to the library.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static CompilationReference Library(string name, string source) =>
        CSharpCompilation.Create(name, [CSharpSyntaxTree.ParseText(source)], TestCompilationReferences.CreateDefault(), new(OutputKind.DynamicallyLinkedLibrary))
            .ToMetadataReference();

    /// <summary>Creates the consumer compilation.</summary>
    /// <param name="source">The consumer's source.</param>
    /// <param name="libraries">The libraries it references.</param>
    /// <returns>The compilation.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static CSharpCompilation Consume(string source, params MetadataReference[] libraries) =>
        CSharpCompilation.Create(
            Consumer,
            [CSharpSyntaxTree.ParseText(source)],
            [.. TestCompilationReferences.CreateDefault(), .. libraries],
            new(OutputKind.DynamicallyLinkedLibrary));
}
