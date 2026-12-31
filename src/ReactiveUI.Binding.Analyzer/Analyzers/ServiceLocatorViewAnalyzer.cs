// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using ReactiveUI.Binding.Helpers;
using ReactiveUI.Binding.SourceGenerators;
using ReactiveUI.Binding.SourceGenerators.Helpers;

namespace ReactiveUI.Binding.Analyzer.Analyzers;

/// <summary>Reports a view registered only in the service locator, which <c>ResolveView(object)</c> does not ask (RXUIBIND020).</summary>
/// <remarks>
/// <para>
/// <c>ResolveView</c> with a view model held as an object asks the generated view lookup, then the <c>Map</c>
/// registrations. A view model with a generated view is still found through the service locator, because its generated
/// resolver asks the service locator first. So a registration is reported only when this project has no generated view
/// and no <c>Map</c> for the view model.
/// </para>
/// <para>
/// Registrations, views and mappings can each be in any file, so they are collected as the compilation is analysed and
/// compared when it ends. A registration or mapping made in another assembly, or through a container, is not seen, so
/// the diagnostic is information rather than a warning.
/// </para>
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class ServiceLocatorViewAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The metadata name of ReactiveUI.SourceGenerators' generic <c>[IViewFor&lt;T&gt;]</c>, which also generates a view.</summary>
    private const string SourceGeneratorsViewAttribute = "ReactiveUI.SourceGenerators.IViewForAttribute`1";

    /// <summary>The short name of the attribute that leaves a view out of the generated lookup.</summary>
    private const string ExcludeAttributeName = "ExcludeFromViewRegistrationAttribute";

    /// <summary>The diagnostics this analyzer reports.</summary>
    private static readonly ImmutableArray<DiagnosticDescriptor> ReportedDiagnostics =
        new[] { DiagnosticWarnings.ServiceLocatorOnlyView, DiagnosticWarnings.CompetingViews, DiagnosticWarnings.CompetingViewsAcrossAssemblies }
            .ToImmutableArray();

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ReportedDiagnostics;

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        ArgumentExceptionHelper.ThrowIfNull(context);
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            var lean = start.Compilation.GetTypeByMetadataName(Constants.IViewForGenericMetadataName);
            var reactive = start.Compilation.GetTypeByMetadataName(Constants.ReactiveIViewForGenericMetadataName);
            if (lean is null && reactive is null)
            {
                return;
            }

            var state = new ViewRegistrations(lean, reactive, start.Compilation.GetTypeByMetadataName(SourceGeneratorsViewAttribute))
            {
                LeanExclude = start.Compilation.GetTypeByMetadataName(Constants.LeanViewNamespacePrefix + ExcludeAttributeName),
                ReactiveExclude = start.Compilation.GetTypeByMetadataName(Constants.ReactiveViewNamespacePrefix + ExcludeAttributeName),
            };
            start.RegisterSymbolAction(symbolContext => state.CollectView((INamedTypeSymbol)symbolContext.Symbol, symbolContext.Compilation), SymbolKind.NamedType);
            start.RegisterOperationAction(operationContext => state.CollectInvocation((IInvocationOperation)operationContext.Operation), OperationKind.Invocation);
            start.RegisterCompilationEndAction(state.Report);
        });
    }

    /// <summary>What one compilation registers, generates and maps, collected from every file.</summary>
    /// <param name="lean">The lean runtime's <c>IViewFor&lt;T&gt;</c>, or null when it is not referenced.</param>
    /// <param name="reactive">The System.Reactive runtime's <c>IViewFor&lt;T&gt;</c>, or null when it is not referenced.</param>
    /// <param name="viewAttribute">ReactiveUI.SourceGenerators' <c>[IViewFor&lt;T&gt;]</c>, or null when it is not declared.</param>
    private sealed class ViewRegistrations(INamedTypeSymbol? lean, INamedTypeSymbol? reactive, INamedTypeSymbol? viewAttribute)
    {
        /// <summary>The service locator methods that register a service by its type argument or a <c>typeof</c> argument.</summary>
        private static readonly string[] RegistrationMethods = ["Register", "RegisterLazySingleton", "RegisterConstant"];

        /// <summary>The view models that have a generated view or a mapping.</summary>
        private readonly ConcurrentDictionary<ITypeSymbol, bool> _covered = new(SymbolEqualityComparer.Default);

        /// <summary>The service locator registrations of a view, with the view model each is for.</summary>
        private readonly ConcurrentQueue<(ITypeSymbol ViewModel, Location Location)> _registrations = new();

        /// <summary>The view models and contracts the views claim.</summary>
        private readonly ViewClaims _claims = new();

        /// <summary>Gets the lean runtime's <c>[ExcludeFromViewRegistration]</c>, or null when it is not referenced.</summary>
        public INamedTypeSymbol? LeanExclude { get; init; }

        /// <summary>Gets the System.Reactive runtime's <c>[ExcludeFromViewRegistration]</c>, or null when it is not referenced.</summary>
        public INamedTypeSymbol? ReactiveExclude { get; init; }

        /// <summary>Records what a class the generators register a view for claims.</summary>
        /// <param name="type">The declared type.</param>
        /// <param name="compilation">The assembly whose dispatch must be able to name the view.</param>
        /// <remarks>
        /// A class marked <c>[ExcludeFromViewRegistration]</c> gets no view from the binding generator, so it is skipped
        /// unless <c>[RegisterView]</c> registers it.
        /// </remarks>
        public void CollectView(INamedTypeSymbol type, Compilation compilation)
        {
            if (type is not { TypeKind: TypeKind.Class, IsAbstract: false })
            {
                return;
            }

            var excluded = IsExcluded(type);
            if (HasRegisterView(type))
            {
                CollectMarkedView(type, compilation, excluded);
                return;
            }

            if (excluded)
            {
                return;
            }

            if (InterfaceViewModel(type) is { } declared)
            {
                RecordView(type, declared, compilation, ContractOf(type), isMarked: false, isDeclaredByAttribute: false);
                return;
            }

            foreach (var attribute in type.GetAttributes())
            {
                if (AttributeViewModel(attribute) is { } viewModel)
                {
                    RecordView(type, viewModel, compilation, ContractOf(type), isMarked: false, isDeclaredByAttribute: true);
                }
            }
        }

        /// <summary>Reports each registration whose view model this project neither generates a view for nor maps.</summary>
        /// <param name="context">The compilation end context.</param>
        public void Report(CompilationAnalysisContext context)
        {
            _claims.Report(context);

            foreach (var (viewModel, location) in _registrations)
            {
                if (!_covered.ContainsKey(viewModel))
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        DiagnosticWarnings.ServiceLocatorOnlyView,
                        location,
                        viewModel.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
                }
            }
        }

        /// <summary>Records a <c>Map</c> of a view model, or a service locator registration of a view.</summary>
        /// <param name="invocation">The invocation.</param>
        public void CollectInvocation(IInvocationOperation invocation)
        {
            var method = invocation.TargetMethod;
            if (method.Name.StartsWith("Map", StringComparison.Ordinal) && method.TypeArguments is [var mapped, ..] && IsViewLocatorType(method.ContainingType))
            {
                _covered[mapped] = true;
            }
            else if (Array.IndexOf(RegistrationMethods, method.Name) >= 0 && method.ContainingNamespace.ToDisplayString() == "Splat")
            {
                CollectRegistration(invocation);
            }
        }

        /// <summary>Checks whether a type is the view locator or its mapping builder, which both add mappings.</summary>
        /// <param name="type">The method's containing type.</param>
        /// <returns><see langword="true"/> for <c>DefaultViewLocator</c> or <c>ViewMappingBuilder</c> in either flavour.</returns>
        private static bool IsViewLocatorType(INamedTypeSymbol type) =>
            type.Name is "DefaultViewLocator" or "ViewMappingBuilder"
            && type.ContainingNamespace.ToDisplayString() is "ReactiveUI.Binding" or "ReactiveUI.Binding.Reactive";

        /// <summary>Reads only contracts defined by the binding runtime, treating an empty contract as the default.</summary>
        /// <param name="view">The concrete view.</param>
        /// <returns>The contract to dispatch on.</returns>
        private static string ContractOf(INamedTypeSymbol view)
        {
            foreach (var attribute in view.GetAttributes())
            {
                if (attribute.AttributeClass is { Name: "ViewContractAttribute" } type
                    && (NativeTypeIdentity.Matches(type, Constants.ViewContractAttributeMetadataName)
                        || NativeTypeIdentity.Matches(type, "ReactiveUI.Binding.Reactive.ViewContractAttribute"))
                    && attribute.ConstructorArguments is [{ Value: string contract }])
                {
                    return contract;
                }
            }

            return string.Empty;
        }

        /// <summary>Checks for <c>[RegisterView]</c>.</summary>
        /// <param name="type">The view.</param>
        /// <returns><see langword="true"/> when the view carries it.</returns>
        private static bool HasRegisterView(INamedTypeSymbol type)
        {
            foreach (var attribute in type.GetAttributes())
            {
                if (MarkedViewAttributes.IsRegisterView(attribute))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Records the claims of a view marked <c>[RegisterView]</c>.</summary>
        /// <param name="type">The view.</param>
        /// <param name="compilation">The assembly containing the view.</param>
        /// <param name="excluded">Whether the view is also marked <c>[ExcludeFromViewRegistration]</c>.</param>
        private void CollectMarkedView(INamedTypeSymbol type, Compilation compilation, bool excluded)
        {
            var declared = InterfaceViewModel(type);
            foreach (var attribute in type.GetAttributes())
            {
                declared ??= AttributeViewModel(attribute);
            }

            foreach (var attribute in type.GetAttributes())
            {
                if (MarkedViewAttributes.IsRegisterView(attribute) && MarkedViewAttributes.ViewModelOf(attribute, declared) is { } viewModel)
                {
                    RecordView(type, viewModel, compilation, MarkedViewAttributes.ContractOf(attribute) ?? string.Empty, isMarked: true, isDeclaredByAttribute: false);
                }
            }

            // The binding generator also registers the view under its [ViewContract].
            var viewContract = ContractOf(type);
            if (!excluded && viewContract.Length > 0 && declared is not null)
            {
                RecordView(type, declared, compilation, viewContract, isMarked: true, isDeclaredByAttribute: false);
            }
        }

        /// <summary>Gets the view model of the first <c>IViewFor&lt;T&gt;</c> a class implements.</summary>
        /// <param name="type">The class.</param>
        /// <returns>The view model, or <see langword="null"/>.</returns>
        private ITypeSymbol? InterfaceViewModel(INamedTypeSymbol type)
        {
            foreach (var iface in type.AllInterfaces)
            {
                if (ViewModelOf(iface) is { } viewModel)
                {
                    return viewModel;
                }
            }

            return null;
        }

        /// <summary>Gets the view model an <c>[IViewFor&lt;T&gt;]</c> names.</summary>
        /// <param name="attribute">The attribute.</param>
        /// <returns>The view model, or <see langword="null"/> for another attribute.</returns>
        private ITypeSymbol? AttributeViewModel(AttributeData attribute) =>
            attribute.AttributeClass is { TypeArguments: [var viewModel] } attributeClass
            && SymbolEqualityComparer.Default.Equals(attributeClass.OriginalDefinition, viewAttribute)
                ? viewModel
                : null;

        /// <summary>Records a view's claim, and that its view model has a generated view.</summary>
        /// <param name="view">The view class.</param>
        /// <param name="model">The view model.</param>
        /// <param name="compilation">The assembly containing the generated resolver.</param>
        /// <param name="contract">The contract; an empty string for none.</param>
        /// <param name="isMarked">Whether <c>[RegisterView]</c> makes the claim.</param>
        /// <param name="isDeclaredByAttribute">Whether the view model comes from <c>[IViewFor]</c>.</param>
        private void RecordView(
            INamedTypeSymbol view,
            ITypeSymbol model,
            Compilation compilation,
            string contract,
            bool isMarked,
            bool isDeclaredByAttribute)
        {
            if (!ExtractorValidation.IsReachableFromGeneratedCode(view, compilation))
            {
                return;
            }

            _covered[model] = true;
            _claims.Add(new(
                model.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                contract,
                view.ToDisplayString(),
                view.Locations[0],
                isMarked,
                isDeclaredByAttribute));
        }

        /// <summary>Records a service locator registration of a view, named by type argument or by a <c>typeof</c> argument.</summary>
        /// <param name="invocation">The registration call.</param>
        private void CollectRegistration(IInvocationOperation invocation)
        {
            if (invocation.TargetMethod.TypeArguments is [var service] && ViewModelOf(service) is { } viewModel)
            {
                _registrations.Enqueue((viewModel, invocation.Syntax.GetLocation()));
                return;
            }

            foreach (var argument in invocation.Arguments)
            {
                if (argument.Value is ITypeOfOperation { TypeOperand: var operand } && ViewModelOf(operand) is { } registered)
                {
                    _registrations.Enqueue((registered, invocation.Syntax.GetLocation()));
                }
            }
        }

        /// <summary>Checks whether a view is marked <c>[ExcludeFromViewRegistration]</c> in either flavour.</summary>
        /// <param name="type">The view.</param>
        /// <returns><see langword="true"/> when the generator leaves it out.</returns>
        private bool IsExcluded(INamedTypeSymbol type)
        {
            foreach (var attribute in type.GetAttributes())
            {
                if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, LeanExclude)
                    || SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, ReactiveExclude))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Returns the view model of an <c>IViewFor&lt;T&gt;</c> in either flavour.</summary>
        /// <param name="type">The type to check.</param>
        /// <returns>The type argument, or null when the type is not an <c>IViewFor&lt;T&gt;</c>.</returns>
        private ITypeSymbol? ViewModelOf(ITypeSymbol type) =>
            type is INamedTypeSymbol { TypeArguments: [var viewModel] } named
            && (SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, lean) || SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, reactive))
                ? viewModel
                : null;
    }
}
