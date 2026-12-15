// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.SourceGenerators.CodeFixers.Extensions;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Checks the fully qualified metadata names the code-fix analyzers compare types by.</summary>
public sealed class CodeFixTypeNameTests
{
    /// <summary>Types in the global namespace, in a namespace, and nested, are named as metadata names them.</summary>
    /// <param name="metadataName">The type's metadata name, which is also the expected name.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    [Arguments("TopLevel")]
    [Arguments("Outer.Inner.Named")]
    [Arguments("Outer.Inner.Named+Nested")]
    [Arguments("Outer.Inner.Generic`1")]
    public async Task HasFullyQualifiedMetadataName_MatchesTheMetadataName(string metadataName)
    {
        var compilation = CSharpCompilation.Create(
            nameof(CodeFixTypeNameTests),
            [CSharpSyntaxTree.ParseText("public class TopLevel { } namespace Outer.Inner { public class Named { public class Nested { } } public class Generic<T> { } }")],
            TestCompilationReferences.CreateDefault());
        var type = compilation.GetTypeByMetadataName(metadataName)!;

        await Assert.That(type.HasFullyQualifiedMetadataName(metadataName)).IsTrue();
        await Assert.That(type.HasFullyQualifiedMetadataName("Other")).IsFalse();
    }
}
