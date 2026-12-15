// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis.CSharp.Syntax;
using ReactiveUI.SourceGenerators.Extensions;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Checks which variables the field generators accept.</summary>
public sealed class SyntaxNodeExtensionsTests
{
    /// <summary>Declarations of every kind of variable, each named for the case it covers.</summary>
    private const string Source = """
        public class C
        {
            public int ClassField;
            public event System.Action EventField;
            public void M() { int local = 0; }
        }
        public record R { public int RecordField; }
        public struct S { public int StructField; }
        """;

    /// <summary>Only a variable of a field in a class or record is accepted.</summary>
    /// <param name="name">The variable's name.</param>
    /// <param name="accepted">Whether the variable is accepted.</param>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    [Arguments("ClassField", true)]
    [Arguments("RecordField", true)]
    [Arguments("StructField", false)]
    [Arguments("EventField", false)]
    [Arguments("local", false)]
    public async Task IsFieldOfClassOrRecord_AcceptsClassAndRecordFields(string name, bool accepted)
    {
        var declarator = (await CSharpSyntaxTree.ParseText(Source).GetRootAsync())
            .DescendantNodes()
            .OfType<VariableDeclaratorSyntax>()
            .Single(declarator => declarator.Identifier.ValueText == name);

        await Assert.That(declarator.IsFieldOfClassOrRecord()).IsEqualTo(accepted);
    }

    /// <summary>A node that declares no variable is not accepted.</summary>
    /// <returns>A task that represents the asynchronous test operation.</returns>
    [Test]
    public async Task IsFieldOfClassOrRecord_RejectsOtherNodes()
    {
        var type = (await CSharpSyntaxTree.ParseText(Source).GetRootAsync()).DescendantNodes().OfType<ClassDeclarationSyntax>().First();

        await Assert.That(type.IsFieldOfClassOrRecord()).IsFalse();
    }
}
