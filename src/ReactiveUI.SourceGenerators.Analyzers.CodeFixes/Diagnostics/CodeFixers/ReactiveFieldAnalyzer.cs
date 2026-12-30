// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using ReactiveUI.SourceGenerators.CodeGeneration;
using static ReactiveUI.SourceGenerators.CodeFixers.Diagnostics.DiagnosticDescriptors;

namespace ReactiveUI.SourceGenerators.CodeFixers;

/// <summary>Detects writes that bypass a reactive setter and exposes the partial property refactoring.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ReactiveFieldAnalyzer : DiagnosticAnalyzer
{
    /// <summary>Gets the diagnostics reported for reactive fields.</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(ReactiveFieldWriteRule, ReactiveFieldToPartialPropertyRule);

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            if (start.Compilation.GetTypeByMetadataName("ReactiveUI.SourceGenerators.ReactiveAttribute") is not { } reactive)
            {
                return;
            }

            start.RegisterOperationAction(
                operation => AnalyzeWrite(in operation, reactive),
                OperationKind.SimpleAssignment,
                OperationKind.CompoundAssignment,
                OperationKind.CoalesceAssignment,
                OperationKind.DeconstructionAssignment,
                OperationKind.Increment,
                OperationKind.Decrement);

            if (((CSharpCompilation)start.Compilation).LanguageVersion > LanguageVersion.CSharp12)
            {
                start.RegisterSymbolAction(symbol => AnalyzeDeclaration(in symbol, reactive), SymbolKind.Field);
            }
        });
    }

    /// <summary>Only private storage can be removed without changing the type's public contract.</summary>
    /// <param name="context">The field declaration.</param>
    /// <param name="reactive">The compilation's reactive attribute.</param>
    private static void AnalyzeDeclaration(in SymbolAnalysisContext context, INamedTypeSymbol reactive)
    {
        if (context.Symbol is IFieldSymbol { DeclaredAccessibility: Accessibility.Private, IsVolatile: false } field
            && IsReactive(field, reactive))
        {
            context.ReportDiagnostic(Diagnostic.Create(ReactiveFieldToPartialPropertyRule, field.Locations[0], field.Name));
        }
    }

    /// <summary>Inspects only the assignment target, never its inputs.</summary>
    /// <param name="context">The operation writing to a value.</param>
    /// <param name="reactive">The compilation's reactive attribute.</param>
    private static void AnalyzeWrite(in OperationAnalysisContext context, INamedTypeSymbol reactive)
    {
        var target = context.Operation is IAssignmentOperation assignment
            ? assignment.Target
            : ((IIncrementOrDecrementOperation)context.Operation).Target;
        AnalyzeTarget(in context, target, reactive);
    }

    /// <summary>Checks each element of a deconstruction independently.</summary>
    /// <param name="context">The operation writing to the target.</param>
    /// <param name="target">The assigned location.</param>
    /// <param name="reactive">The compilation's reactive attribute.</param>
    private static void AnalyzeTarget(in OperationAnalysisContext context, IOperation target, INamedTypeSymbol reactive)
    {
        if (target is ITupleOperation tuple)
        {
            foreach (var element in tuple.Elements)
            {
                AnalyzeTarget(in context, element, reactive);
            }
        }
        else if (target is IFieldReferenceOperation reference && IsReactive(reference.Field, reactive))
        {
            var name = reference.Field.Name;
            context.ReportDiagnostic(Diagnostic.Create(ReactiveFieldWriteRule, reference.Syntax.GetLastToken().GetLocation(), name, GeneratedMemberNames.Property(name)));
        }
    }

    /// <summary>Identifies mutable instance storage with the exact ReactiveUI attribute.</summary>
    /// <param name="field">The targeted field.</param>
    /// <param name="reactive">The compilation's reactive attribute.</param>
    /// <returns>Whether a generated setter handles writes to the field.</returns>
    private static bool IsReactive(IFieldSymbol field, INamedTypeSymbol reactive)
    {
        if (!field.IsStatic && !field.IsReadOnly)
        {
            foreach (var attribute in field.GetAttributes())
            {
                if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, reactive))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
