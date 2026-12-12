// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ReactiveUI.SourceGenerators.Extensions;

/// <summary>Syntax-only checks that let a transform skip semantic work it would find empty.</summary>
internal static class SyntaxNodeExtensions
{
    /// <summary>Provides extension members for a syntax node.</summary>
    /// <param name="syntaxNode">The syntax node to extend.</param>
    extension(SyntaxNode syntaxNode)
    {
        /// <summary>Determines whether a declaration carries a documentation comment, from its leading trivia alone.</summary>
        /// <returns>Whether the declaration has a <c>///</c> or <c>/** */</c> documentation comment.</returns>
        /// <remarks>
        /// Asking the symbol for its documentation parses and formats the comment's XML, allocating even when there is
        /// none; reading the trivia first skips that for the common undocumented member.
        /// </remarks>
        internal bool HasDocumentationComment()
        {
            foreach (var trivia in syntaxNode.GetLeadingTrivia())
            {
                if (trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) || trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Determines whether a node is a variable of a field declared in a class or a record.</summary>
        /// <returns>Whether the node declares a class or record field.</returns>
        /// <remarks>A variable declarator always sits in a variable declaration, so its grandparent exists.</remarks>
        internal bool IsFieldOfClassOrRecord() =>
            syntaxNode is VariableDeclaratorSyntax
            && syntaxNode.Parent!.Parent is FieldDeclarationSyntax { Parent: ClassDeclarationSyntax or RecordDeclarationSyntax };
    }
}
