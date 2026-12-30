// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using ReactiveUI.SourceGenerators.Helpers;
using static ReactiveUI.SourceGenerators.CodeFixers.Diagnostics.DiagnosticDescriptors;

namespace ReactiveUI.SourceGenerators.CodeFixers;

/// <summary>Reports ReactiveUI properties whose partial declarations are incomplete.</summary>
/// <seealso cref="Microsoft.CodeAnalysis.Diagnostics.DiagnosticAnalyzer" />
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ReactiveAttributeMisuseAnalyzer : DiagnosticAnalyzer
{
    /// <summary>Gets a set of descriptors for the diagnostics that this analyzer is capable of producing.</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(ReactiveAttributeRequiresPartialRule, InvalidReactiveDependencyRule);

    /// <summary>Called once at session start to register actions in the analysis context.</summary>
    /// <param name="context">The analysis context.</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(static nodeContext => AnalyzeProperty(in nodeContext), SyntaxKind.PropertyDeclaration);
        context.RegisterOperationAction(static operation => AnalyzeDependencies(in operation), OperationKind.Attribute);
    }

    /// <summary>Checks dependent names in the final compilation, where generated properties are visible.</summary>
    /// <param name="context">The attribute and the member it annotates.</param>
    private static void AnalyzeDependencies(in OperationAnalysisContext context)
    {
        if (((IAttributeOperation)context.Operation).Operation is not IObjectCreationOperation
            {
                Constructor.ContainingType: { } type,
                Arguments: [{ Value: IArrayCreationOperation { Initializer: { } values } }],
            }
            || !AttributeDefinitions.IsGeneratorAttribute(type, AttributeDefinitions.ReactiveName)
            || context.ContainingSymbol.ContainingType is not { } owner)
        {
            return;
        }

        foreach (var value in values.ElementValues)
        {
            if (value.ConstantValue.Value is string name && !string.IsNullOrWhiteSpace(name)
                && !IsReadableProperty(context.Operation.SemanticModel!, owner, value.Syntax.SpanStart, name))
            {
                context.ReportDiagnostic(Diagnostic.Create(InvalidReactiveDependencyRule, value.Syntax.GetLocation(), name, owner.Name));
            }
        }
    }

    /// <summary>Includes inherited properties whose getters are accessible from the notifying type.</summary>
    /// <param name="model">The consumer's semantic model.</param>
    /// <param name="owner">The notifying type.</param>
    /// <param name="position">The argument's source position.</param>
    /// <param name="name">The dependent property name.</param>
    /// <returns>Whether the dependency can be read from the generated accessor.</returns>
    private static bool IsReadableProperty(SemanticModel model, INamedTypeSymbol owner, int position, string name)
    {
        foreach (var member in model.LookupSymbols(position, owner, name))
        {
            if (member is IPropertySymbol { IsStatic: false, IsIndexer: false, GetMethod: { } getter }
                && model.Compilation.IsSymbolAccessibleWithin(getter, owner))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Analyzes a property declaration for a ReactiveUI attribute.</summary>
    /// <param name="context">The syntax-node analysis context.</param>
    private static void AnalyzeProperty(in SyntaxNodeAnalysisContext context)
    {
        // The action is registered for property declarations only.
        var property = (PropertyDeclarationSyntax)context.Node;

        // Only care about scenarios where the user explicitly used `[Reactive]`.
        if (!HasReactiveAttribute(property.AttributeLists))
        {
            return;
        }

        // Generation requires: property is `partial` and containing type is `partial`.
        var propertyIsPartial = property.Modifiers.Any(SyntaxKind.PartialKeyword);

        var containingType = property.FirstAncestorOrSelf<TypeDeclarationSyntax>();
        var containingTypeIsPartial = containingType?.Modifiers.Any(SyntaxKind.PartialKeyword) == true;

        if (propertyIsPartial && containingTypeIsPartial)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(ReactiveAttributeRequiresPartialRule, property.Identifier.GetLocation()));
    }

    /// <summary>Determines whether an attribute list contains the ReactiveUI reactive attribute.</summary>
    /// <param name="attributeLists">The attribute lists to inspect.</param>
    /// <returns><see langword="true"/> when the ReactiveUI reactive attribute is present.</returns>
    private static bool HasReactiveAttribute(SyntaxList<AttributeListSyntax> attributeLists)
    {
        foreach (var list in attributeLists)
        {
            foreach (var attr in list.Attributes)
            {
                var name = attr.Name.ToString();
                if (name.EndsWith("Reactive", StringComparison.Ordinal) || name.EndsWith("ReactiveAttribute", StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
