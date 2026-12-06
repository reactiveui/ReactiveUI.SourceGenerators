// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis.CSharp;
using ReactiveUI.Binding.SourceGenerators.Helpers;

namespace ReactiveUI.Binding.SourceGenerators.Tests.Helpers;

/// <summary>Checks how a selector's last link is read through its wrappers.</summary>
public class PathSyntaxTests
{
    /// <summary>The last link names the same member however it is written.</summary>
    /// <param name="expression">The selector body.</param>
    /// <param name="conditional">Whether the last member is written after <c>?.</c>.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [Arguments("x.Child.Name", false)]
    [Arguments("x.Child?.Name", true)]
    [Arguments("(x.Child!.Name)", false)]
    public async Task Link_NamesTheLastMember(string expression, bool conditional)
    {
        var link = PathSyntax.Link(SyntaxFactory.ParseExpression(expression));

        await Assert.That(PathSyntax.IsMember(link)).IsTrue();
        await Assert.That(PathSyntax.Name(link).Identifier.ValueText).IsEqualTo("Name");
        await Assert.That(PathSyntax.IsConditional(link)).IsEqualTo(conditional);
    }
}
