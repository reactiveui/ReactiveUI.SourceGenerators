// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Immutable;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Editing;
using static ReactiveUI.SourceGenerators.CodeFixers.Diagnostics.DiagnosticDescriptors;

namespace ReactiveUI.SourceGenerators.CodeFixers;

/// <summary>Provides fixes for incomplete partial declarations using <c>Reactive</c>.</summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ReactiveAttributeMisuseCodeFixProvider))]
public sealed class ReactiveAttributeMisuseCodeFixProvider : CodeFixProvider
{
    /// <summary>Gets a list of diagnostic IDs that this provider can fix.</summary>
    public override ImmutableArray<string> FixableDiagnosticIds =>
        ImmutableArray.Create(ReactiveAttributeRequiresPartialRule.Id);

    /// <summary>Gets the batch fix provider.</summary>
    /// <returns>The batch fix provider.</returns>
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <summary>Registers the available fixes.</summary>
    /// <param name="context">The code-fix context.</param>
    /// <returns>A task that completes after the fixes are registered.</returns>
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        // A C# document always has a syntax root.
        var root = (await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false))!;
        var diagnostic = context.Diagnostics[0];
        var propertyDeclaration = FindPropertyDeclaration(root, diagnostic.Location.SourceSpan.Start);
        if (propertyDeclaration is null)
        {
            return;
        }

        context.RegisterCodeFix(
            CodeAction.Create(
                title: "Make property and containing type partial",
                createChangedDocument: cancellationToken => MakePartialAsync(context.Document, propertyDeclaration, cancellationToken),
                equivalenceKey: "Make property and containing type partial"),
            diagnostic);
    }

    /// <summary>Makes a property and its containing type partial.</summary>
    /// <param name="document">The source document.</param>
    /// <param name="property">The property to update.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The updated document.</returns>
    private static async Task<Document> MakePartialAsync(Document document, PropertyDeclarationSyntax property, CancellationToken cancellationToken)
    {
        var editor = await DocumentEditor.CreateAsync(document, cancellationToken).ConfigureAwait(false);
        editor.ReplaceNode(property, AddPartialModifier(property));

        var containingType = property.FirstAncestorOrSelf<TypeDeclarationSyntax>();
        if (containingType is not null)
        {
            editor.ReplaceNode(containingType, AddPartialModifier(containingType));
        }

        return editor.GetChangedDocument();
    }

    /// <summary>Adds a partial modifier to a property when it does not already have one.</summary>
    /// <param name="property">The property to update.</param>
    /// <returns>The property with a partial modifier.</returns>
    private static PropertyDeclarationSyntax AddPartialModifier(PropertyDeclarationSyntax property) =>
        HasModifier(property.Modifiers, SyntaxKind.PartialKeyword) ? property : property.WithModifiers(WithPartial(property.Modifiers));

    /// <summary>Adds a partial modifier to a type when it does not already have one.</summary>
    /// <param name="type">The type to update.</param>
    /// <returns>The type with a partial modifier.</returns>
    private static TypeDeclarationSyntax AddPartialModifier(TypeDeclarationSyntax type) =>
        HasModifier(type.Modifiers, SyntaxKind.PartialKeyword) ? type : type.WithModifiers(WithPartial(type.Modifiers));

    /// <summary>Inserts <c>partial</c> after the accessibility and <c>required</c> modifiers.</summary>
    /// <param name="modifiers">The modifiers, which do not contain <c>partial</c>.</param>
    /// <returns>The modifiers with <c>partial</c> inserted.</returns>
    private static SyntaxTokenList WithPartial(in SyntaxTokenList modifiers)
    {
        var insertIndex = 0;
        for (var i = 0; i < modifiers.Count; i++)
        {
            if (IsAccessibilityModifier(modifiers[i]) || modifiers[i].IsKind(SyntaxKind.RequiredKeyword))
            {
                insertIndex = i + 1;
            }
        }

        return modifiers.Insert(insertIndex, SyntaxFactory.Token(SyntaxKind.PartialKeyword));
    }

    /// <summary>Finds the property declaration containing a source position.</summary>
    /// <param name="root">The syntax-tree root.</param>
    /// <param name="position">The source position.</param>
    /// <returns>The containing property declaration, when present.</returns>
    private static PropertyDeclarationSyntax? FindPropertyDeclaration(SyntaxNode root, int position)
    {
        for (SyntaxNode? current = root.FindToken(position).Parent; current is not null; current = current.Parent)
        {
            if (current is PropertyDeclarationSyntax propertyDeclaration)
            {
                return propertyDeclaration;
            }
        }

        return null;
    }

    /// <summary>Determines whether a modifier list contains a token of the specified kind.</summary>
    /// <param name="modifiers">The modifiers to inspect.</param>
    /// <param name="kind">The token kind to find.</param>
    /// <returns><see langword="true"/> when the token is present.</returns>
    private static bool HasModifier(in SyntaxTokenList modifiers, SyntaxKind kind)
    {
        foreach (var modifier in modifiers)
        {
            if (modifier.IsKind(kind))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Determines whether a modifier is an accessibility modifier.</summary>
    /// <param name="modifier">The modifier to inspect.</param>
    /// <returns><see langword="true"/> when the modifier controls accessibility.</returns>
    private static bool IsAccessibilityModifier(SyntaxToken modifier) =>
        modifier.IsKind(SyntaxKind.PublicKeyword)
        || modifier.IsKind(SyntaxKind.InternalKeyword)
        || modifier.IsKind(SyntaxKind.PrivateKeyword)
        || modifier.IsKind(SyntaxKind.ProtectedKeyword);
}
