// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;
using ReactiveUI.SourceGenerators.Helpers;

namespace ReactiveUI.SourceGenerators.Models;

/// <summary>A view without <c>[RegisterView]</c>, and what its view model derives from.</summary>
/// <param name="View">The view.</param>
/// <param name="ViewModelSupertypes">The fully qualified base types and interfaces of its view model.</param>
internal sealed record UnmarkedViewInfo(RegisteredViewInfo View, EquatableArray<string> ViewModelSupertypes)
{
    /// <summary>Reads a class as a view without <c>[RegisterView]</c>.</summary>
    /// <param name="view">The class.</param>
    /// <param name="compilation">The compilation.</param>
    /// <param name="token">The cancellation token.</param>
    /// <returns>The view, or <see langword="null"/> when the class is not one the dispatch could answer with.</returns>
    internal static UnmarkedViewInfo? From(INamedTypeSymbol view, Compilation compilation, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (view.IsAbstract || view.IsFileLocal || !view.TypeParameters.IsEmpty || !compilation.IsSymbolAccessibleWithin(view, compilation.Assembly))
        {
            return null;
        }

        var fromInterface = ViewModelFromInterfaces(view);
        var viewModel = fromInterface ?? ViewModelFromAttribute(view);
        if (viewModel is null || !compilation.IsSymbolAccessibleWithin(viewModel, compilation.Assembly) || IsMarkedOrExcluded(view))
        {
            return null;
        }

        var registration = new RegisteredViewInfo(Name(view), Name(viewModel), ContractOf(view), HasAttribute(view, "SingleInstanceViewAttribute"))
        {
            IsUnmarked = true,
            IsDeclaredByAttribute = fromInterface is null,
            CanConstruct = HasParameterlessConstructor(view),
            Specificity = SpecificityOf(viewModel),
        };

        return new(registration, Supertypes(viewModel));
    }

    /// <summary>Counts the classes and interfaces a view model converts to, so a derived one ranks above its bases.</summary>
    /// <param name="viewModel">The view model.</param>
    /// <returns>The rank.</returns>
    internal static int SpecificityOf(ITypeSymbol viewModel)
    {
        // An interface also converts to object, although Roslyn reports no BaseType for it.
        var rank = viewModel.AllInterfaces.Length + (viewModel.TypeKind == TypeKind.Interface ? 1 : 0);
        for (var parent = viewModel.BaseType; parent is not null; parent = parent.BaseType)
        {
            rank++;
        }

        return rank;
    }

    /// <summary>Gets the view model of the first <c>IViewFor&lt;T&gt;</c> a class implements.</summary>
    /// <param name="view">The class.</param>
    /// <returns>The view model, or <see langword="null"/>.</returns>
    private static ITypeSymbol? ViewModelFromInterfaces(INamedTypeSymbol view)
    {
        foreach (var iface in view.AllInterfaces)
        {
            if (iface is { Name: "IViewFor", TypeArguments: [var viewModel] })
            {
                return viewModel;
            }
        }

        return null;
    }

    /// <summary>Gets the view model <c>[IViewFor&lt;T&gt;]</c> names.</summary>
    /// <param name="view">The class.</param>
    /// <returns>The view model, or <see langword="null"/>.</returns>
    private static ITypeSymbol? ViewModelFromAttribute(INamedTypeSymbol view)
    {
        foreach (var attribute in view.GetAttributes())
        {
            if (attribute.AttributeClass is { Name: "IViewForAttribute", TypeArguments: [var viewModel] })
            {
                return viewModel;
            }
        }

        return null;
    }

    /// <summary>Checks whether a view is registered by <c>[RegisterView]</c>, or left out of registration.</summary>
    /// <param name="view">The view.</param>
    /// <returns><see langword="true"/> when the view is not an unmarked view.</returns>
    private static bool IsMarkedOrExcluded(INamedTypeSymbol view) =>
        HasAttribute(view, "RegisterViewAttribute") || HasAttribute(view, "ExcludeFromViewRegistrationAttribute");

    /// <summary>Checks for an attribute by its class name.</summary>
    /// <param name="view">The view.</param>
    /// <param name="attributeName">The attribute class name.</param>
    /// <returns><see langword="true"/> when the view carries it.</returns>
    private static bool HasAttribute(INamedTypeSymbol view, string attributeName)
    {
        foreach (var attribute in view.GetAttributes())
        {
            if (attribute.AttributeClass!.Name == attributeName)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets the contract <c>[ViewContract]</c> names.</summary>
    /// <param name="view">The view.</param>
    /// <returns>The contract, or <see langword="null"/> for none.</returns>
    private static string? ContractOf(INamedTypeSymbol view)
    {
        foreach (var attribute in view.GetAttributes())
        {
            if (attribute.AttributeClass!.Name == "ViewContractAttribute"
                && attribute.ConstructorArguments is [{ Value: string { Length: > 0 } contract }])
            {
                return contract;
            }
        }

        return null;
    }

    /// <summary>Checks for a constructor generated code can call without arguments.</summary>
    /// <param name="view">The view.</param>
    /// <returns><see langword="true"/> when there is one.</returns>
    private static bool HasParameterlessConstructor(INamedTypeSymbol view)
    {
        foreach (var constructor in view.InstanceConstructors)
        {
            if (constructor.Parameters.IsEmpty && constructor.DeclaredAccessibility is Accessibility.Public or Accessibility.Internal)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Names everything a view model derives from or implements.</summary>
    /// <param name="viewModel">The view model.</param>
    /// <returns>The fully qualified names.</returns>
    private static EquatableArray<string> Supertypes(ITypeSymbol viewModel)
    {
        var names = new List<string>();
        for (var parent = viewModel.BaseType; parent is not null; parent = parent.BaseType)
        {
            names.Add(Name(parent));
        }

        foreach (var iface in viewModel.AllInterfaces)
        {
            names.Add(Name(iface));
        }

        return new(names.ToArray());
    }

    /// <summary>Names a type as generated code writes it.</summary>
    /// <param name="type">The type.</param>
    /// <returns>The fully qualified name.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static string Name(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
}
