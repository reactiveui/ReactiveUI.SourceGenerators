// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.CodeAnalysis.Formatting;
using ReactiveUI.SourceGenerators.CodeGeneration;
using ReactiveUI.SourceGenerators.Helpers;
using static ReactiveUI.SourceGenerators.CodeFixers.Diagnostics.DiagnosticDescriptors;

namespace ReactiveUI.SourceGenerators.CodeFixers;

/// <summary>Redirects assignments to the generated property and converts removable private storage to a partial property.</summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ReactiveFieldCodeFixProvider))]
public sealed class ReactiveFieldCodeFixProvider : CodeFixProvider
{
    /// <summary>The last language version that needs a separate backing field, unnamed in Roslyn 4.8.</summary>
    private const int CSharp13 = 1300;

    /// <inheritdoc/>
    public override ImmutableArray<string> FixableDiagnosticIds =>
        ImmutableArray.Create(ReactiveFieldWriteRule.Id, ReactiveFieldToPartialPropertyRule.Id);

    /// <inheritdoc/>
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <inheritdoc/>
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var ct = context.CancellationToken;
        var root = (await context.Document.GetSyntaxRootAsync(ct).ConfigureAwait(false))!;
        var node = root.FindToken(context.Span.Start).Parent;
        var model = (await context.Document.GetSemanticModelAsync(ct).ConfigureAwait(false))!;
        if (node is IdentifierNameSyntax identifier)
        {
            RegisterWrite(in context, root, model, identifier);
        }
        else if (node is VariableDeclaratorSyntax { Parent.Parent: FieldDeclarationSyntax declaration } variable)
        {
            await RegisterDeclarationAsync(context, root, model, variable, declaration).ConfigureAwait(false);
        }
    }

    /// <summary>Retains the receiver of a qualified write and avoids capturing a local with the property's name.</summary>
    /// <param name="context">The diagnostic to fix.</param>
    /// <param name="root">The document root.</param>
    /// <param name="model">The file containing the assignment.</param>
    /// <param name="identifier">The field reference.</param>
    private static void RegisterWrite(in CodeFixContext context, SyntaxNode root, SemanticModel model, IdentifierNameSyntax identifier)
    {
        if (model.GetSymbolInfo(identifier, context.CancellationToken).Symbol is not IFieldSymbol field
            || GeneratedProperty(field) is not { SetMethod: { IsInitOnly: false } setter } property
            || !model.IsAccessible(identifier.SpanStart, setter))
        {
            return;
        }

        var name = SyntaxFactory.IdentifierName(GeneratedMemberNames.Escape(property.Name));
        ExpressionSyntax replacement = identifier.Parent is MemberAccessExpressionSyntax or AssignmentExpressionSyntax { Parent: InitializerExpressionSyntax }
            ? name
            : SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, SyntaxFactory.ThisExpression(), name);
        RegisterReplacement(in context, root, identifier, replacement.WithTriviaFrom(identifier), $"Write through {property.Name}");
    }

    /// <summary>Uses the real generated declaration to preserve setter visibility, inheritance and required members.</summary>
    /// <param name="context">The diagnostic to fix.</param>
    /// <param name="root">The document root.</param>
    /// <param name="model">The file containing the field.</param>
    /// <param name="variable">The declarator to replace.</param>
    /// <param name="declaration">The complete field declaration.</param>
    /// <returns>The registration task.</returns>
    private static async Task RegisterDeclarationAsync(
        CodeFixContext context,
        SyntaxNode root,
        SemanticModel model,
        VariableDeclaratorSyntax variable,
        FieldDeclarationSyntax declaration)
    {
        var ct = context.CancellationToken;
        if (declaration.Declaration.Variables.Count != 1 || declaration.ContainsDirectives
            || model.GetDeclaredSymbol(variable, ct) is not IFieldSymbol field
            || GeneratedProperty(field) is not { } property
            || !CanReplaceStorage(field, property.Name, variable)
            || !PreservesAttributes(field, property))
        {
            return;
        }

        var generated = (PropertyDeclarationSyntax)await property.DeclaringSyntaxReferences[0].GetSyntaxAsync(ct).ConfigureAwait(false);
        var references = await SymbolFinder.FindReferencesAsync(field, context.Document.Project.Solution, ct).ConfigureAwait(false);
        foreach (var reference in references)
        {
            foreach (var location in reference.Locations)
            {
                if (location.Location.SourceTree != generated.SyntaxTree)
                {
                    return;
                }
            }
        }

        var replacement = PartialDeclaration(declaration, variable, generated);
        RegisterReplacement(in context, root, declaration, replacement, "Convert to a reactive partial property");
    }

    /// <summary>Finds the property written by the field generator, excluding user members with the same name.</summary>
    /// <param name="field">The original storage.</param>
    /// <returns>The generated property, or null when generation failed or its name is ambiguous.</returns>
    private static IPropertySymbol? GeneratedProperty(IFieldSymbol field) =>
        field.ContainingType.GetMembers(GeneratedMemberNames.Property(field.Name)) is [IPropertySymbol property]
        && property.Locations[0].SourceTree is { } tree
        && tree.FilePath.EndsWith(".Properties.g.cs", StringComparison.Ordinal)
            ? property
            : null;

    /// <summary>C# 13 cannot initialize a partial property implemented through a separate generated field.</summary>
    /// <param name="field">The original storage.</param>
    /// <param name="property">The generated name.</param>
    /// <param name="variable">The original initializer and language version.</param>
    /// <returns>Whether the replacement can provide equivalent storage.</returns>
    private static bool CanReplaceStorage(IFieldSymbol field, string property, VariableDeclaratorSyntax variable)
    {
        if ((int)((CSharpParseOptions)variable.SyntaxTree.Options).LanguageVersion > CSharp13)
        {
            return true;
        }

        var storage = GeneratedMemberNames.BackingField(property);
        return variable.Initializer is null && (storage == field.Name || field.ContainingType.GetMembers(storage).IsEmpty);
    }

    /// <summary>Only move annotations that already apply to the generated property.</summary>
    /// <param name="field">The declared field.</param>
    /// <param name="property">The generated property.</param>
    /// <returns>Whether moving the field's annotations preserves their targets.</returns>
    private static bool PreservesAttributes(IFieldSymbol field, IPropertySymbol property)
    {
        foreach (var attribute in field.GetAttributes())
        {
            var type = attribute.AttributeClass!;
            if (!AttributeDefinitions.IsGeneratorAttribute(type, AttributeDefinitions.ReactiveName) && !HasAttribute(property, type))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Checks attribute type identity, including aliases.</summary>
    /// <param name="property">The generated property.</param>
    /// <param name="type">The annotation type.</param>
    /// <returns>Whether the generator forwarded the annotation.</returns>
    private static bool HasAttribute(IPropertySymbol property, INamedTypeSymbol type)
    {
        foreach (var candidate in property.GetAttributes())
        {
            if (SymbolEqualityComparer.Default.Equals(candidate.AttributeClass, type))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Copies the property signature without implementation attributes or generated bodies.</summary>
    /// <param name="field">The original field declaration.</param>
    /// <param name="variable">The field initializer.</param>
    /// <param name="generated">The concrete property the generator produced.</param>
    /// <returns>The new defining declaration.</returns>
    private static PropertyDeclarationSyntax PartialDeclaration(
        FieldDeclarationSyntax field,
        VariableDeclaratorSyntax variable,
        PropertyDeclarationSyntax generated)
    {
        var attributes = field.AttributeLists;
        for (var index = 0; index < attributes.Count; index++)
        {
            var list = attributes[index];
            if (list.Target is not null)
            {
                attributes = attributes.Replace(list, list.WithTarget(null));
            }
        }

        var accessors = generated.AccessorList!.Accessors;
        var property = SyntaxFactory.PropertyDeclaration(field.Declaration.Type, generated.Identifier.WithoutTrivia())
            .WithAttributeLists(attributes)
            .WithModifiers(generated.Modifiers.Add(SyntaxFactory.Token(SyntaxKind.PartialKeyword)))
            .AddAccessorListAccessors(DeclarationOnly(accessors[0]), DeclarationOnly(accessors[1]));
        if (variable.Initializer is not null)
        {
            property = property.WithInitializer(variable.Initializer).WithSemicolonToken(field.SemicolonToken);
        }

        return property.WithTriviaFrom(field).WithAdditionalAnnotations(Formatter.Annotation);
    }

    /// <summary>Retains the kind and accessibility of an implemented accessor.</summary>
    /// <param name="accessor">The accessor to declare.</param>
    /// <returns>An accessor ending with a semicolon.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static AccessorDeclarationSyntax DeclarationOnly(AccessorDeclarationSyntax accessor) =>
        SyntaxFactory.AccessorDeclaration(accessor.Kind())
            .WithModifiers(accessor.Modifiers)
            .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.SemicolonToken));

    /// <summary>Offers a single syntax replacement in the current document.</summary>
    /// <param name="context">The diagnostic to fix.</param>
    /// <param name="root">The document root.</param>
    /// <param name="original">The user declaration or reference.</param>
    /// <param name="replacement">The corresponding property declaration or reference.</param>
    /// <param name="title">The code action label.</param>
    private static void RegisterReplacement(in CodeFixContext context, SyntaxNode root, SyntaxNode original, SyntaxNode replacement, string title)
    {
        var document = context.Document;
        var diagnostic = context.Diagnostics[0];
        context.RegisterCodeFix(
            CodeAction.Create(title, _ => Task.FromResult(document.WithSyntaxRoot(root.ReplaceNode(original, replacement))), diagnostic.Id),
            diagnostic);
    }
}
