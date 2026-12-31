// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using static ReactiveUI.SourceGenerators.CodeFixers.Diagnostics.DiagnosticDescriptors;

namespace ReactiveUI.SourceGenerators.CodeFixers;

/// <summary>Reports a <c>[RegisterView]</c> whose registration a reader of the view cannot tell from its attributes.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ViewRegistrationAnalyzer : DiagnosticAnalyzer
{
    /// <summary>Gets the diagnostics this analyzer reports.</summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(
            ViewContractsDisagreeRule,
            ViewSingletonIgnoredRule,
            ViewExclusionIgnoredRule,
            ViewRegisteredTwiceRule,
            AmbiguousViewModelRule);

    /// <summary>Registers the view analysis.</summary>
    /// <param name="context">The analysis context.</param>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is null.</exception>
    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(static symbolContext => Analyze(symbolContext), SymbolKind.NamedType);
    }

    /// <summary>Checks one type the generator registers a view for.</summary>
    /// <param name="context">The symbol analysis context.</param>
    private static void Analyze(in SymbolAnalysisContext context)
    {
        // Abstract and open generic views get no registration.
        if (context.Symbol is not INamedTypeSymbol { IsAbstract: false, TypeParameters.IsEmpty: true } type)
        {
            return;
        }

        var attributes = type.GetAttributes();
        var registrations = ReadRegistrations(attributes, out var hasPlainForm);
        if (registrations is null)
        {
            return;
        }

        var viewModels = ViewModels(type, attributes);
        if (hasPlainForm)
        {
            ReportAmbiguousViewModel(context, viewModels, registrations);
        }

        for (var i = 0; i < registrations.Count; i++)
        {
            var registration = registrations[i];
            if (registration.ViewModel is null)
            {
                registrations[i] = registration with { ViewModel = viewModels.Count > 0 ? viewModels[0] : null };
            }
        }

        // A plain [RegisterView] on a class that is a view for nothing registers nothing.
        _ = registrations.RemoveAll(static registration => registration.ViewModel is null);
        if (registrations.Count > 0)
        {
            ReportDisagreements(context, attributes, registrations);
        }
    }

    /// <summary>Reads each <c>[RegisterView]</c> on a type.</summary>
    /// <param name="attributes">The type's attributes.</param>
    /// <param name="hasPlainForm">Whether one of them has no type argument.</param>
    /// <returns>The registrations, or <see langword="null"/> when the type has none.</returns>
    private static List<Registration>? ReadRegistrations(ImmutableArray<AttributeData> attributes, out bool hasPlainForm)
    {
        hasPlainForm = false;
        List<Registration>? result = null;
        foreach (var attribute in attributes)
        {
            if (attribute.AttributeClass is not { Name: "RegisterViewAttribute" } attributeClass
                || attributeClass.ContainingNamespace.ToDisplayString() != "ReactiveUI.SourceGenerators")
            {
                continue;
            }

            var viewModel = attributeClass.TypeArguments.Length == 1 ? attributeClass.TypeArguments[0] : null;
            hasPlainForm |= viewModel is null;
            string? contract = null;
            var isSingleton = false;
            foreach (var argument in attribute.NamedArguments)
            {
                if (argument.Key == "Contract")
                {
                    contract = argument.Value.Value as string;
                }
                else if (argument.Key == "IsSingleton")
                {
                    isSingleton = argument.Value.Value is true;
                }
            }

            (result ??= []).Add(new(viewModel, contract ?? string.Empty, isSingleton));
        }

        return result;
    }

    /// <summary>Lists the view models a type is a view for, the one the plain <c>[RegisterView]</c> takes first.</summary>
    /// <param name="type">The view.</param>
    /// <param name="attributes">The view's attributes.</param>
    /// <returns>The view models.</returns>
    private static List<ITypeSymbol> ViewModels(INamedTypeSymbol type, ImmutableArray<AttributeData> attributes)
    {
        var result = new List<ITypeSymbol>();
        foreach (var iface in type.AllInterfaces)
        {
            if (iface is { Name: "IViewFor", TypeArguments.Length: 1 })
            {
                result.Add(iface.TypeArguments[0]);
            }
        }

        foreach (var attribute in attributes)
        {
            if (result.Count == 0 && attribute.AttributeClass is { Name: "IViewForAttribute", TypeArguments.Length: 1 } attributeClass)
            {
                result.Add(attributeClass.TypeArguments[0]);
            }
        }

        return result;
    }

    /// <summary>Reports a plain <c>[RegisterView]</c> on a view of several view models that are not all named.</summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="viewModels">The view models, the registered one first.</param>
    /// <param name="registrations">The registrations.</param>
    private static void ReportAmbiguousViewModel(in SymbolAnalysisContext context, List<ITypeSymbol> viewModels, List<Registration> registrations)
    {
        for (var i = 1; i < viewModels.Count; i++)
        {
            var other = viewModels[i];
            if (SymbolEqualityComparer.Default.Equals(other, viewModels[0]) || IsNamed(registrations, other))
            {
                continue;
            }

            Report(context, AmbiguousViewModelRule, context.Symbol.Name, viewModels[0].Name, other.Name);
            return;
        }
    }

    /// <summary>Checks whether a <c>[RegisterView&lt;T&gt;]</c> names a view model.</summary>
    /// <param name="registrations">The registrations.</param>
    /// <param name="viewModel">The view model.</param>
    /// <returns><see langword="true"/> when one does.</returns>
    private static bool IsNamed(List<Registration> registrations, ITypeSymbol viewModel)
    {
        foreach (var registration in registrations)
        {
            if (SymbolEqualityComparer.Default.Equals(registration.ViewModel, viewModel))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Reports the other view attributes that say something else than <c>[RegisterView]</c>.</summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="attributes">The view's attributes.</param>
    /// <param name="registrations">The registrations.</param>
    private static void ReportDisagreements(
        in SymbolAnalysisContext context,
        ImmutableArray<AttributeData> attributes,
        List<Registration> registrations)
    {
        ReportRegisteredTwice(context, registrations);
        foreach (var attribute in attributes)
        {
            if (attribute.AttributeClass is not { } attributeClass || !IsBindingAttribute(attributeClass))
            {
                continue;
            }

            if (attributeClass.Name == "ViewContractAttribute"
                && attribute.ConstructorArguments is [{ Value: string { Length: > 0 } contract }])
            {
                ReportContract(context, registrations, contract);
            }
            else if (attributeClass.Name == "SingleInstanceViewAttribute")
            {
                ReportFirst(context, ViewSingletonIgnoredRule, registrations, static registration => !registration.IsSingleton);
            }
            else if (attributeClass.Name == "ExcludeFromViewRegistrationAttribute")
            {
                // With a contract the attribute still keeps the view from answering a request without one.
                ReportFirst(context, ViewExclusionIgnoredRule, registrations, static registration => registration.Contract.Length == 0);
            }
        }
    }

    /// <summary>Checks whether an attribute is one of ReactiveUI.Binding's.</summary>
    /// <param name="attributeClass">The attribute class.</param>
    /// <returns><see langword="true"/> for either runtime flavour.</returns>
    private static bool IsBindingAttribute(INamedTypeSymbol attributeClass) =>
        attributeClass.ContainingNamespace.ToDisplayString() is "ReactiveUI.Binding" or "ReactiveUI.Binding.Reactive";

    /// <summary>Reports a <c>[ViewContract]</c> that no <c>[RegisterView]</c> repeats.</summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="registrations">The registrations.</param>
    /// <param name="contract">The <c>[ViewContract]</c> contract.</param>
    private static void ReportContract(in SymbolAnalysisContext context, List<Registration> registrations, string contract)
    {
        foreach (var registration in registrations)
        {
            if (registration.Contract == contract)
            {
                return;
            }
        }

        var first = registrations[0];
        Report(context, ViewContractsDisagreeRule, context.Symbol.Name, first.ViewModel!.Name, Describe(first.Contract), contract);
    }

    /// <summary>Reports the first registration that matches.</summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="rule">The rule.</param>
    /// <param name="registrations">The registrations.</param>
    /// <param name="matches">Which registration the rule is about.</param>
    private static void ReportFirst(
        in SymbolAnalysisContext context,
        DiagnosticDescriptor rule,
        List<Registration> registrations,
        Func<Registration, bool> matches)
    {
        foreach (var registration in registrations)
        {
            if (!matches(registration))
            {
                continue;
            }

            Report(context, rule, context.Symbol.Name, registration.ViewModel!.Name, Describe(registration.Contract));
            return;
        }
    }

    /// <summary>Reports two registrations of one view model and contract that disagree about keeping one instance.</summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="registrations">The registrations.</param>
    private static void ReportRegisteredTwice(in SymbolAnalysisContext context, List<Registration> registrations)
    {
        for (var i = 1; i < registrations.Count; i++)
        {
            for (var j = 0; j < i; j++)
            {
                if (!Disagree(registrations[i], registrations[j]))
                {
                    continue;
                }

                var registration = registrations[i];
                Report(context, ViewRegisteredTwiceRule, context.Symbol.Name, registration.ViewModel!.Name, Describe(registration.Contract));
                return;
            }
        }
    }

    /// <summary>Checks whether two registrations serve the same request differently.</summary>
    /// <param name="first">One registration.</param>
    /// <param name="second">The other.</param>
    /// <returns><see langword="true"/> when only one of them keeps a single instance.</returns>
    private static bool Disagree(in Registration first, in Registration second) =>
        first.Contract == second.Contract
        && first.IsSingleton != second.IsSingleton
        && SymbolEqualityComparer.Default.Equals(first.ViewModel, second.ViewModel);

    /// <summary>Words a contract for a message.</summary>
    /// <param name="contract">The contract; an empty string for none.</param>
    /// <returns>The words.</returns>
    private static string Describe(string contract) => contract.Length == 0 ? "with no contract" : $"under the contract '{contract}'";

    /// <summary>Reports a rule on the view.</summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="rule">The rule.</param>
    /// <param name="arguments">The message arguments.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Report(in SymbolAnalysisContext context, DiagnosticDescriptor rule, params object?[] arguments) =>
        context.ReportDiagnostic(Diagnostic.Create(rule, context.Symbol.Locations[0], arguments));

    /// <summary>One <c>[RegisterView]</c>.</summary>
    /// <param name="ViewModel">The view model, or <see langword="null"/> before the plain form is resolved.</param>
    /// <param name="Contract">The contract; an empty string for none.</param>
    /// <param name="IsSingleton">Whether one instance is kept.</param>
    private readonly record struct Registration(ITypeSymbol? ViewModel, string Contract, bool IsSingleton);
}
