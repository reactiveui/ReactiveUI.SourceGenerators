// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using ReactiveUI.SourceGenerators.CodeGeneration;
using ReactiveUI.SourceGenerators.Helpers;
using static ReactiveUI.SourceGenerators.CodeFixers.Diagnostics.DiagnosticDescriptors;

namespace ReactiveUI.SourceGenerators.CodeFixers;

/// <summary>Reports <c>[ReactiveCommand]</c> methods and options the command generator cannot use.</summary>
/// <remarks>
/// The generator skips what it cannot generate from without a word, so these are reported here. The rules are the
/// generator's own, from the <see cref="ReactiveCommandRules"/> both compile.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ReactiveCommandAnalyzer : DiagnosticAnalyzer
{
    /// <summary>Gets the diagnostics this analyzer reports.</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(
            InvalidReactiveCommandMethodSignatureRule,
            AsyncVoidReactiveCommandMethodRule,
            UnresolvedReactiveCommandSchedulerRule,
            InvalidCommandConditionRule,
            CommandNameCollisionRule,
            InvalidCommandNameRule);

    /// <summary>Registers the method analysis.</summary>
    /// <param name="context">The analysis context.</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(static nodeContext => AnalyzeMethod(in nodeContext), SyntaxKind.MethodDeclaration);
    }

    /// <summary>Analyzes a method declaration that carries an attribute.</summary>
    /// <param name="context">The syntax-node analysis context.</param>
    private static void AnalyzeMethod(in SyntaxNodeAnalysisContext context)
    {
        if (context.Node is not MethodDeclarationSyntax { AttributeLists.Count: > 0 } declaration
            || context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken) is not { } method
            || FindReactiveCommandAttribute(method) is not { } attribute)
        {
            return;
        }

        if (ReactiveCommandSignature.ReadName(method, attribute) is not { } name)
        {
            context.ReportDiagnostic(Diagnostic.Create(InvalidReactiveCommandMethodSignatureRule, declaration.Identifier.GetLocation(), method.Name));
        }
        else if (ReactiveCommandSignature.IsValidIdentifier(name))
        {
            CheckNames(context, method, name, declaration.Identifier.GetLocation());
        }

        if (ReactiveCommandRules.IsAsyncVoid(method))
        {
            context.ReportDiagnostic(Diagnostic.Create(AsyncVoidReactiveCommandMethodRule, declaration.Identifier.GetLocation(), method.Name));
        }

        // The method is declared in source, so its attribute was written there as attribute syntax.
        if (((AttributeSyntax)attribute.ApplicationSyntaxReference!.GetSyntax(context.CancellationToken)).ArgumentList is not { } arguments)
        {
            return;
        }

        foreach (var argument in arguments.Arguments)
        {
            AnalyzeOption(context, method, attribute, argument);
        }
    }

    /// <summary>Reports both sites of a conflict, including declarations in another partial file.</summary>
    /// <param name="context">The analysis context.</param>
    /// <param name="method">The command method.</param>
    /// <param name="name">Its command property name.</param>
    /// <param name="location">The method identifier.</param>
    private static void CheckNames(in SyntaxNodeAnalysisContext context, IMethodSymbol method, string name, Location location)
    {
        var owner = method.ContainingType;
        var backing = GeneratedMemberNames.BackingField(name);
        var conflict = ExistingMember(owner, name) ?? ExistingMember(owner, backing);
        if (conflict is null)
        {
            // A successfully emitted command proves the generator checked all partial declarations.
            // Only missing output (or an analyzer-only host) needs the slower search for another command.
            if (!owner.GetMembers(name).IsEmpty)
            {
                return;
            }

            conflict = ConflictingCommand(method, name, backing);
        }

        if (conflict is not null)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                CommandNameCollisionRule,
                location,
                additionalLocations: [conflict.Locations[0]],
                properties: null,
                method.Name,
                conflict.Name));
        }
    }

    /// <summary>Finds a declaration other than this command generator's own output.</summary>
    /// <param name="owner">The command container.</param>
    /// <param name="name">The property or backing-field name to check.</param>
    /// <returns>The conflicting declaration if present.</returns>
    private static ISymbol? ExistingMember(INamedTypeSymbol owner, string name)
    {
        if (owner.Name == name)
        {
            return owner;
        }

        foreach (var member in owner.GetMembers(name))
        {
            if (!member.Locations[0].SourceTree!.FilePath.EndsWith(".ReactiveCommands.g.cs", StringComparison.Ordinal))
            {
                return member;
            }
        }

        return null;
    }

    /// <summary>Finds another method whose generated property or field would conflict.</summary>
    /// <param name="method">The command method.</param>
    /// <param name="name">The generated property.</param>
    /// <param name="backing">Its generated field.</param>
    /// <returns>The other method if the two commands overlap.</returns>
    private static IMethodSymbol? ConflictingCommand(IMethodSymbol method, string name, string backing)
    {
        foreach (var member in method.ContainingType.GetMembers())
        {
            if (member is not IMethodSymbol { MethodKind: MethodKind.Ordinary } candidate
                || SymbolEqualityComparer.Default.Equals(candidate, method)
                || FindReactiveCommandAttribute(candidate) is not { } attribute
                || ReactiveCommandSignature.ReadName(candidate, attribute) is not { } other
                || !ReactiveCommandSignature.IsValidIdentifier(other))
            {
                continue;
            }

            if (Overlaps(other, name, backing))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>Compares both members a command introduces.</summary>
    /// <param name="other">The other command property.</param>
    /// <param name="name">The property being checked.</param>
    /// <param name="backing">Its backing field.</param>
    /// <returns>Whether the two commands share any generated name.</returns>
    private static bool Overlaps(string other, string name, string backing)
    {
        if (other == name || other == backing)
        {
            return true;
        }

        var field = GeneratedMemberNames.BackingField(other);
        return field == name || field == backing;
    }

    /// <summary>Reports an option at its argument when the generator cannot use it.</summary>
    /// <param name="context">The syntax-node analysis context.</param>
    /// <param name="method">The attributed method.</param>
    /// <param name="attribute">The <c>[ReactiveCommand]</c> attribute.</param>
    /// <param name="argument">One of the attribute's arguments.</param>
    private static void AnalyzeOption(in SyntaxNodeAnalysisContext context, IMethodSymbol method, AttributeData attribute, AttributeArgumentSyntax argument)
    {
        var argumentName = argument.NameEquals?.Name.Identifier.ValueText;
        if (argumentName is null || GetNamedString(attribute, argumentName) is not { } name)
        {
            return;
        }

        switch (argumentName)
        {
            case ReactiveCommandRules.CanExecuteArgument
                when ReactiveCommandRules.ResolveCondition(context.Compilation, method.ContainingType, name) is null:
            {
                context.ReportDiagnostic(Diagnostic.Create(InvalidCommandConditionRule, argument.Expression.GetLocation(), name));
                break;
            }

            case ReactiveCommandSignature.NameArgument when !ReactiveCommandSignature.IsValidIdentifier(name):
            {
                context.ReportDiagnostic(Diagnostic.Create(InvalidCommandNameRule, argument.Expression.GetLocation(), name));
                break;
            }

            case ReactiveCommandRules.OutputSchedulerArgument or ReactiveCommandRules.BackgroundSchedulerArgument
                when !ReactiveCommandRules.TryResolveScheduler(context.SemanticModel, argument.SpanStart, method.ContainingType, name, out _):
            {
                context.ReportDiagnostic(Diagnostic.Create(UnresolvedReactiveCommandSchedulerRule, argument.Expression.GetLocation(), argumentName, name));
                break;
            }
        }
    }

    /// <summary>Finds a method's <c>[ReactiveCommand]</c> attribute.</summary>
    /// <param name="method">The method.</param>
    /// <returns>The attribute, or <see langword="null"/> when the method has none.</returns>
    private static AttributeData? FindReactiveCommandAttribute(IMethodSymbol method)
    {
        foreach (var attribute in method.GetAttributes())
        {
            // C# gives an attribute that does not resolve an error type, never a null class.
            if (AttributeDefinitions.IsGeneratorAttribute(attribute.AttributeClass!, AttributeDefinitions.CommandName))
            {
                return attribute;
            }
        }

        return null;
    }

    /// <summary>Gets the string value of an attribute's named argument.</summary>
    /// <param name="attribute">The attribute.</param>
    /// <param name="name">The argument's name.</param>
    /// <returns>The value, or <see langword="null"/> when the argument is absent or not a string.</returns>
    private static string? GetNamedString(AttributeData attribute, string name)
    {
        foreach (var argument in attribute.NamedArguments)
        {
            if (argument.Key == name)
            {
                return argument.Value.Value as string;
            }
        }

        return null;
    }
}
