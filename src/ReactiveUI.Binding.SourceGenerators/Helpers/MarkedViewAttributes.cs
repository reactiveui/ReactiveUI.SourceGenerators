// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;

namespace ReactiveUI.Binding.SourceGenerators.Helpers;

/// <summary>Reads ReactiveUI.SourceGenerators' <c>[RegisterView]</c>, which that generator registers a view for.</summary>
/// <remarks>The attribute is matched by name, because it is declared in an assembly the runtime does not reference.</remarks>
internal static class MarkedViewAttributes
{
    /// <summary>The short name of <c>[RegisterView]</c> and <c>[RegisterView&lt;T&gt;]</c>.</summary>
    private const string RegisterViewName = "RegisterViewAttribute";

    /// <summary>The namespace that declares <c>[RegisterView]</c>.</summary>
    private const string SourceGeneratorsNamespace = "ReactiveUI.SourceGenerators";

    /// <summary>Checks whether an attribute is <c>[RegisterView]</c> or <c>[RegisterView&lt;T&gt;]</c>.</summary>
    /// <param name="attribute">The attribute.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    internal static bool IsRegisterView(AttributeData attribute) =>
        attribute.AttributeClass is { Name: RegisterViewName } type
        && type.ContainingNamespace.ToDisplayString() == SourceGeneratorsNamespace;

    /// <summary>Gets the view model one <c>[RegisterView]</c> names.</summary>
    /// <param name="attribute">The attribute.</param>
    /// <param name="inferred">The view model of the view itself, used by the non-generic form.</param>
    /// <returns>The view model, or <see langword="null"/> when there is none.</returns>
    internal static ITypeSymbol? ViewModelOf(AttributeData attribute, ITypeSymbol? inferred) =>
        attribute.AttributeClass is { TypeArguments: [var named] } ? named : inferred;

    /// <summary>Gets the contract one <c>[RegisterView]</c> names.</summary>
    /// <param name="attribute">The attribute.</param>
    /// <returns>The contract, or <see langword="null"/> for none.</returns>
    internal static string? ContractOf(AttributeData attribute) =>
        Argument(attribute, "Contract") is string { Length: > 0 } contract ? contract : null;

    /// <summary>Checks whether one <c>[RegisterView]</c> keeps a single instance.</summary>
    /// <param name="attribute">The attribute.</param>
    /// <returns><see langword="true"/> when <c>IsSingleton</c> is set.</returns>
    internal static bool IsSingleton(AttributeData attribute) => Argument(attribute, nameof(IsSingleton)) is true;

    /// <summary>Reads one named argument.</summary>
    /// <param name="attribute">The attribute.</param>
    /// <param name="name">The argument's name.</param>
    /// <returns>Its value, or <see langword="null"/> when it is not set.</returns>
    private static object? Argument(AttributeData attribute, string name)
    {
        var arguments = attribute.NamedArguments;
        for (var i = 0; i < arguments.Length; i++)
        {
            if (arguments[i].Key == name)
            {
                return arguments[i].Value.Value;
            }
        }

        return null;
    }
}
