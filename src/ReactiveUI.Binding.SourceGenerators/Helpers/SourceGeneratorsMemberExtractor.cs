// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using ReactiveUI.Binding.SourceGenerators.Models;
using ReactiveUI.Binding.SourceGenerators.Plugins.PropertyRaise;

namespace ReactiveUI.Binding.SourceGenerators.Helpers;

/// <summary>Describes the members ReactiveUI.SourceGenerators adds to a type, following its naming and typing rules.</summary>
/// <remarks>
/// A generator never sees another generator's output, so a call site that binds a property ReactiveUI.SourceGenerators
/// writes has nothing to bind against. Both generators share member names and command signatures so that the
/// binding model exposes exactly the command the consumer will see.
/// </remarks>
internal static class SourceGeneratorsMemberExtractor
{
    /// <summary>The name of the attribute argument that sets the generated setter's accessibility.</summary>
    private const string SetModifierArgument = "SetModifier";

    /// <summary>The name of the attribute argument that sets the generated property's accessibility.</summary>
    private const string AccessModifierArgument = "AccessModifier";

    /// <summary>The metadata name of the command factory in ReactiveUI's System.Reactive flavour.</summary>
    private const string ReactiveCommandFactoryName = "ReactiveUI.Reactive.ReactiveCommand";

    /// <summary>The metadata name of ReactiveUI's command factory.</summary>
    private const string CommandFactoryName = "ReactiveUI.ReactiveCommand";

    /// <summary>The name of the void type a ReactiveUI.Primitives command carries.</summary>
    private const string RxVoidName = "ReactiveUI.Primitives.RxVoid";

    /// <summary>The void type a ReactiveUI.Primitives command carries, fully qualified.</summary>
    private const string RxVoidType = "global::ReactiveUI.Primitives.RxVoid";

    /// <summary>The accessibility of a generated property that takes no access modifier.</summary>
    private const string PublicAccessibility = "public";

    /// <summary>The void type a System.Reactive command carries.</summary>
    private const string UnitType = "global::System.Reactive.Unit";

    /// <summary>The value of the <c>Protected</c> access modifier.</summary>
    private const int ProtectedModifier = 1;

    /// <summary>The value of the <c>Internal</c> access modifier.</summary>
    private const int InternalModifier = 2;

    /// <summary>The value of the <c>Private</c> access modifier.</summary>
    private const int PrivateModifier = 3;

    /// <summary>The value of the <c>InternalProtected</c> access modifier.</summary>
    private const int ProtectedInternalModifier = 4;

    /// <summary>The value of the <c>PrivateProtected</c> access modifier.</summary>
    private const int PrivateProtectedModifier = 5;

    /// <summary>The value of the <c>Init</c> setter modifier.</summary>
    private const int InitModifier = 6;

    /// <summary>The accessor body every generated accessor declaration carries. It never runs.</summary>
    private const string GetAccessor = "get { throw null; }";

    /// <summary>The setter body a generated read-write declaration carries. It never runs.</summary>
    private const string SetAccessor = "set { throw null; }";

    /// <summary>The namespace of Windows Forms, whose views <c>[IViewFor]</c> writes without a <c>BindingRoot</c> property.</summary>
    private const string WinFormsNamespace = "System.Windows.Forms";

    /// <summary>The namespaces whose controls <c>[IViewFor]</c> generates a view for: WPF and WinForms, WinUI, MAUI, Avalonia and Uno.</summary>
    private static readonly string[] ViewBaseNamespaces = ["System.Windows", "Microsoft.UI.Xaml", "Microsoft.Maui", "Avalonia", "Windows.UI.Xaml"];

    /// <summary>Describes the property <c>[Reactive]</c> generates from a field.</summary>
    /// <param name="context">The attribute context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The property, or null when the attribute is misplaced on an event field.</returns>
    /// <remarks>Only fields reach this: the attribute on a partial property marks a property the consumer declares.</remarks>
    internal static SourceGeneratorsMember? ExtractReactive(GeneratorAttributeSyntaxContext context, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (context.TargetSymbol is not IFieldSymbol field)
        {
            return null;
        }

        var setter = ReadInt(context.Attributes[0], SetModifierArgument) switch
        {
            ProtectedModifier => "protected set { }",
            InternalModifier => "internal set { }",
            PrivateModifier => "private set { }",
            ProtectedInternalModifier => "protected internal set { }",
            PrivateProtectedModifier => "private protected set { }",
            InitModifier => "init { }",
            _ => "set { }",
        };

        return FromField(field, PublicAccessibility, setter);
    }

    /// <summary>Describes the property <c>[ReactiveCollection]</c> generates from a field.</summary>
    /// <param name="context">The attribute context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The property, or null when the attribute is misplaced on an event field.</returns>
    internal static SourceGeneratorsMember? ExtractReactiveCollection(GeneratorAttributeSyntaxContext context, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return context.TargetSymbol is IFieldSymbol field ? FromField(field, PublicAccessibility, "set { }") : null;
    }

    /// <summary>Describes the read-only property <c>[BindableDerivedList]</c> generates from a field.</summary>
    /// <param name="context">The attribute context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The property.</returns>
    internal static SourceGeneratorsMember? ExtractBindableDerivedList(GeneratorAttributeSyntaxContext context, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return FromField((IFieldSymbol)context.TargetSymbol, ReadAccessibility(context.Attributes[0]), null);
    }

    /// <summary>Describes the command property <c>[ReactiveCommand]</c> generates from a method.</summary>
    /// <param name="context">The attribute context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The property, or null when the method takes more than one parameter the command could carry.</returns>
    internal static SourceGeneratorsMember? ExtractReactiveCommand(GeneratorAttributeSyntaxContext context, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var method = (IMethodSymbol)context.TargetSymbol;
        if (PartialTypeRaisePlugin.DescribeDeclaration(method.ContainingType) is not { } declaration)
        {
            return null;
        }

        if (ReactiveCommandSignature.Read(method, context.Attributes[0], SymbolDisplayFormat.FullyQualifiedFormat) is not { IsValidName: true } signature)
        {
            return null;
        }

        var (commandNamespace, voidType) = ReadCommandApi(context.SemanticModel.Compilation);
        var property = new PooledStringBuilder()
            .Append(ReadAccessibility(context.Attributes[0]))
            .Append(' ')
            .Append(commandNamespace)
            .Append(".ReactiveCommand<")
            .Append(signature.Input ?? voidType)
            .Append(", ")
            .Append(signature.Output ?? voidType)
            .Append("> ")
            .Append(signature.Name)
            .Append(" { ")
            .Append(GetAccessor)
            .Append(" }")
            .ToStringAndReturn();

        return new(declaration, null, property);
    }

    /// <summary>Describes the <c>IReactiveObject</c> implementation <c>[IReactiveObject]</c> adds to a class.</summary>
    /// <param name="context">The attribute context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The interface, or null when the compilation has no <c>IReactiveObject</c> to implement.</returns>
    internal static SourceGeneratorsMember? ExtractIReactiveObject(GeneratorAttributeSyntaxContext context, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var reactiveObject = context.SemanticModel.Compilation.GetTypeByMetadataName(Constants.IReactiveObjectMetadataName);
        return reactiveObject is not null
            && PartialTypeRaisePlugin.DescribeDeclaration((INamedTypeSymbol)context.TargetSymbol) is { } declaration
            ? new(declaration, TypeName(reactiveObject), null)
            : null;
    }

    /// <summary>Describes the <c>IViewFor&lt;T&gt;</c> implementation <c>[IViewFor]</c> adds to a view.</summary>
    /// <param name="context">The attribute context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The interface and the properties that implement it, or null when no runtime declares <c>IViewFor&lt;T&gt;</c>, the
    /// view model does not bind, the class is not partial, or it is not a UI control.
    /// </returns>
    /// <remarks>
    /// ReactiveUI.SourceGenerators only writes a view for a control of a UI framework it knows, so a class with any other
    /// base gains nothing here either. Every view gains <c>ViewModel</c> and the explicit <c>IViewFor.ViewModel</c>; every
    /// view but a Windows Forms one also gains <c>BindingRoot</c>. The view model is bound where the class is declared, as
    /// the view locator binds it.
    /// </remarks>
    internal static SourceGeneratorsMember? ExtractIViewFor(GeneratorAttributeSyntaxContext context, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var view = (INamedTypeSymbol)context.TargetSymbol;
        if (ViewBaseNamespace(view) is not { } baseNamespace
            || ViewRegistrationExtractor.ReferencedViewNamespace(context.SemanticModel.Compilation) is not { } prefix
            || ViewRegistrationExtractor.ResolveViewModel(context.Attributes[0], context.SemanticModel, context.TargetNode.SpanStart, ct) is not { } viewModel
            || PartialTypeRaisePlugin.DescribeDeclaration(view) is not { } declaration)
        {
            return null;
        }

        var viewModelType = TypeName(viewModel);
        var members = new PooledStringBuilder()
            .Append(PublicAccessibility).Append(' ').Append(viewModelType).Append(" ViewModel { ").Append(GetAccessor).Append(' ').Append(SetAccessor).Append(" } ");
        if (baseNamespace != WinFormsNamespace)
        {
            _ = members.Append(PublicAccessibility).Append(' ').Append(viewModelType).Append(" BindingRoot { ").Append(GetAccessor).Append(" } ");
        }

        var property = members
            .Append("object global::").Append(prefix).Append("IViewFor.ViewModel { ").Append(GetAccessor).Append(' ').Append(SetAccessor).Append(" }")
            .ToStringAndReturn();

        return new(declaration, $"global::{prefix}IViewFor<{viewModelType}>", property);
    }

    /// <summary>Describes the property generated from a field.</summary>
    /// <param name="field">The field.</param>
    /// <param name="accessibility">The property's accessibility.</param>
    /// <param name="setter">The setter declaration, or null for a read-only property.</param>
    /// <returns>The property, or null when its name would repeat the field's or its type is not partial.</returns>
    private static SourceGeneratorsMember? FromField(IFieldSymbol field, string accessibility, string? setter)
    {
        var name = GeneratedMemberNames.Property(field.Name);
        if (string.Equals(name, field.Name, StringComparison.Ordinal)
            || PartialTypeRaisePlugin.DescribeDeclaration(field.ContainingType) is not { } declaration)
        {
            return null;
        }

        var property = new PooledStringBuilder()
            .Append(accessibility)
            .Append(' ')
            .Append(TypeName(field.Type))
            .Append(' ')
            .Append(name)
            .Append(" { ")
            .Append(GetAccessor);
        if (setter is not null)
        {
            _ = property.Append(' ').Append(setter);
        }

        return new(declaration, null, property.Append(" }").ToStringAndReturn());
    }

    /// <summary>Reads which ReactiveUI declares the command type, and the type a command without a value carries.</summary>
    /// <param name="compilation">The compilation.</param>
    /// <returns>The command type's namespace and the void type, both fully qualified.</returns>
    private static (string Namespace, string VoidType) ReadCommandApi(Compilation compilation)
    {
        if (compilation.GetTypeByMetadataName(ReactiveCommandFactoryName) is not null)
        {
            return ("global::ReactiveUI.Reactive", UnitType);
        }

        var command = compilation.GetTypeByMetadataName(CommandFactoryName);
        return ("global::ReactiveUI", command is not null && CreatesRxVoid(command) ? RxVoidType : UnitType);
    }

    /// <summary>Determines whether ReactiveUI's command factory creates commands over <c>RxVoid</c>.</summary>
    /// <param name="command">The <c>ReactiveCommand</c> factory class.</param>
    /// <returns><see langword="true"/> when a <c>Create</c> overload returns a command typed with <c>RxVoid</c>.</returns>
    private static bool CreatesRxVoid(INamedTypeSymbol command)
    {
        foreach (var member in command.GetMembers("Create"))
        {
            if (member is not IMethodSymbol { ReturnType: INamedTypeSymbol returnType })
            {
                continue;
            }

            foreach (var argument in returnType.TypeArguments)
            {
                if (argument.ToDisplayString() == RxVoidName)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Reads the generated property's accessibility from a <c>PropertyAccessModifier</c> argument.</summary>
    /// <param name="attribute">The attribute.</param>
    /// <returns>The accessibility keywords.</returns>
    private static string ReadAccessibility(AttributeData attribute) =>
        ReadInt(attribute, AccessModifierArgument) switch
        {
            ProtectedModifier => "protected",
            InternalModifier => "internal",
            PrivateModifier => "private",
            ProtectedInternalModifier => "protected internal",
            PrivateProtectedModifier => "private protected",
            _ => PublicAccessibility,
        };

    /// <summary>Reads an enum-valued named argument of an attribute.</summary>
    /// <param name="attribute">The attribute.</param>
    /// <param name="name">The argument's name.</param>
    /// <returns>The argument's value, or zero when it is not set.</returns>
    private static int ReadInt(AttributeData attribute, string name)
    {
        foreach (var argument in attribute.NamedArguments)
        {
            if (argument.Key == name && argument.Value.Value is int value)
            {
                return value;
            }
        }

        return 0;
    }

    /// <summary>Finds the UI framework of the control a class derives from, among those <c>[IViewFor]</c> generates a view for.</summary>
    /// <param name="view">The class.</param>
    /// <returns>
    /// <see cref="WinFormsNamespace"/> for a Windows Forms control, the matching entry of <see cref="ViewBaseNamespaces"/>
    /// for any other, or null when no base type's full name starts with one.
    /// </returns>
    private static string? ViewBaseNamespace(INamedTypeSymbol view)
    {
        for (var current = view.BaseType; current is not null; current = current.BaseType)
        {
            var name = current.ToDisplayString();
            if (name.StartsWith(WinFormsNamespace, StringComparison.Ordinal))
            {
                return WinFormsNamespace;
            }

            foreach (var prefix in ViewBaseNamespaces)
            {
                if (name.StartsWith(prefix, StringComparison.Ordinal))
                {
                    return prefix;
                }
            }
        }

        return null;
    }

    /// <summary>Writes a type's fully qualified name.</summary>
    /// <param name="type">The type.</param>
    /// <returns>The name, starting with <c>global::</c> where the type has a namespace.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string TypeName(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
}
