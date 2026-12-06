// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.SourceGenerators.Extensions;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Checks the declaration keyword the generators write for a type.</summary>
public sealed class INamedTypeSymbolExtensionsTests
{
    /// <summary>A type that is not a class, struct or interface has no keyword a partial declaration could use.</summary>
    /// <param name="typeName">The metadata name of the type.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    [Arguments("Choice")]
    [Arguments("Callback")]
    public async Task GetTypeString_OtherKinds_Throw(string typeName)
    {
        var type = CSharpCompilation.Create(
                nameof(INamedTypeSymbolExtensionsTests),
                [CSharpSyntaxTree.ParseText("public enum Choice { A } public delegate void Callback();")],
                TestCompilationReferences.CreateDefault())
            .GetTypeByMetadataName(typeName)!;

        await Assert.That(type.GetTypeString).Throws<InvalidOperationException>();
    }
}
