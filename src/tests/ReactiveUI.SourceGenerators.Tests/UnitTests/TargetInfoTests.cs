// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.SourceGenerators.Models;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Checks the file hint names the attribute generators write a type's output under.</summary>
public sealed class TargetInfoTests
{
    /// <summary>A plain type keeps its metadata name, and a file-local type's angle brackets become underscores.</summary>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task FileHintName_ReplacesAngleBracketsOnly()
    {
        var compilation = CSharpCompilation.Create(
            nameof(TargetInfoTests),
            [CSharpSyntaxTree.ParseText("namespace N { public class Plain { } file class Hidden { } }", path: "Hidden.cs")],
            TestCompilationReferences.CreateDefault());
        var plain = compilation.GetTypeByMetadataName("N.Plain")!;
        var hidden = plain.ContainingNamespace.GetTypeMembers("Hidden")[0];

        var plainHint = TargetInfo.From(plain).FileHintName;
        var hiddenHint = TargetInfo.From(hidden).FileHintName;

        await Assert.That(plainHint).IsEqualTo("N.Plain");
        await Assert.That(hidden.MetadataName).Contains('<');
        await Assert.That(hiddenHint).DoesNotContain('<');
        await Assert.That(hiddenHint).DoesNotContain('>');
        await Assert.That(hiddenHint).EndsWith("__Hidden");
    }
}
