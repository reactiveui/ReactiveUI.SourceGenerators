// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ReactiveUI.SourceGenerators.CodeGeneration;

/// <summary>Classifies a command once during extraction. Only names and flags cross the incremental pipeline.</summary>
/// <param name="Name">The property exposed by the command.</param>
/// <param name="Input">The single command input, or null.</param>
/// <param name="Output">The result after unwrapping one asynchronous or observable layer, or null for void.</param>
/// <param name="IsTask">Whether to use the task factory.</param>
/// <param name="IsValueTask">Whether the factory needs an adapter to Task.</param>
/// <param name="IsObservable">Whether to use the observable factory.</param>
/// <param name="HasCancellationToken">Whether the task factory supplies a trailing cancellation token.</param>
internal readonly record struct ReactiveCommandSignature(
    string Name,
    string? Input,
    string? Output,
    bool IsTask,
    bool IsValueTask,
    bool IsObservable,
    bool HasCancellationToken)
{
    /// <summary>The argument that overrides the generated command property name.</summary>
    internal const string NameArgument = "Name";

    /// <summary>The argument that opts a value task into the asynchronous command factory.</summary>
    private const string AwaitValueTaskArgument = "AwaitValueTask";

    /// <summary>The framework namespace shared by the supported contracts.</summary>
    private const string SystemNamespace = "System";

    /// <summary>Gets whether the chosen command name is a plain C# identifier.</summary>
    internal bool IsValidName => IsValidIdentifier(Name);

    /// <summary>Checks the exact property name written in a command declaration.</summary>
    /// <param name="name">A name override or the generated name.</param>
    /// <returns>Whether it can be written verbatim.</returns>
    internal static bool IsValidIdentifier(string name) =>
        SyntaxFacts.IsValidIdentifier(name) && SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None;

    /// <summary>Gets the command name for diagnostics without traversing result interfaces or formatting types.</summary>
    /// <param name="method">The annotated method.</param>
    /// <param name="attribute">Its command attribute.</param>
    /// <returns>The requested name, or null if the command cannot call the method.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static string? ReadName(IMethodSymbol method, AttributeData attribute) =>
        ReadName(method, attribute, out _, out _, out _);

    /// <summary>Reads the contract shared by command emission and binding discovery.</summary>
    /// <param name="method">The annotated method.</param>
    /// <param name="attribute">Its command attribute.</param>
    /// <param name="format">The consuming generator's type format.</param>
    /// <returns>The generated signature, or null for a method that cannot be called by a command.</returns>
    internal static ReactiveCommandSignature? Read(IMethodSymbol method, AttributeData attribute, SymbolDisplayFormat format)
    {
        if (ReadName(method, attribute, out var task, out var input, out var hasToken) is not { } name)
        {
            return null;
        }

        var result = method.ReturnType;
        var observable = task is null ? ObservableType(result) : null;
        return new(
            name,
            input?.ToDisplayString(format),
            method.ReturnsVoid ? null : ResultType(result, task ?? observable)?.ToDisplayString(format),
            task is not null,
            task?.Name == "ValueTask",
            observable is not null,
            hasToken);
    }

    /// <summary>Finds the task that supplies the command result, including a derived task's base type.</summary>
    /// <param name="type">The method's declared return type.</param>
    /// <param name="awaitValueTask">Whether a value task should be awaited.</param>
    /// <returns>The constructed task type, or null for synchronous results.</returns>
    internal static INamedTypeSymbol? TaskType(ITypeSymbol type, bool awaitValueTask)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current is INamedTypeSymbol { Arity: <= 1, ContainingType: null } named
                && (named.Name == "Task" || (awaitValueTask && named.Name == "ValueTask"))
                && named.ContainingNamespace is
                {
                    Name: "Tasks",
                    ContainingNamespace: { Name: "Threading", ContainingNamespace: { Name: SystemNamespace, ContainingNamespace.IsGlobalNamespace: true } },
                })
            {
                return named;
            }
        }

        return null;
    }

    /// <summary>Finds the stream returned by the method, excluding containers whose elements are streams.</summary>
    /// <param name="type">The declared return type.</param>
    /// <returns>The observable interface and its element type, or null for ordinary data.</returns>
    internal static INamedTypeSymbol? ObservableType(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol named && IsStreamInterface(named))
        {
            return named;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (IsStreamInterface(contract))
            {
                return contract;
            }
        }

        return null;
    }

    /// <summary>Reads options that affect command identity and result type.</summary>
    /// <param name="attribute">The command attribute.</param>
    /// <returns>The optional name override and the value-task policy.</returns>
    private static (string? Name, bool AwaitValueTask) ReadOptions(AttributeData attribute)
    {
        string? name = null;
        var awaitValueTask = false;
        foreach (var option in attribute.NamedArguments)
        {
            if (option.Key == NameArgument)
            {
                name = option.Value.Value as string;
            }
            else if (option.Key == AwaitValueTaskArgument)
            {
                awaitValueTask = option.Value.Value is true;
            }
        }

        return (name, awaitValueTask);
    }

    /// <summary>Reads the method shape needed by all three callers while the symbols are local to extraction.</summary>
    /// <param name="method">The annotated method.</param>
    /// <param name="attribute">Its command attribute.</param>
    /// <param name="task">The task type an asynchronous command awaits.</param>
    /// <param name="input">The input type if present.</param>
    /// <param name="hasToken">Whether execution takes a cancellation token.</param>
    /// <returns>The command property name for a supported method, or null.</returns>
    private static string? ReadName(
        IMethodSymbol method,
        AttributeData attribute,
        out INamedTypeSymbol? task,
        out ITypeSymbol? input,
        out bool hasToken)
    {
        var (name, awaitValueTask) = ReadOptions(attribute);
        task = TaskType(method.ReturnType, awaitValueTask);

        // A property on the containing type has no scope for a method's type parameters.
        return TryReadParameters(method, task is not null, out input, out hasToken)
            && !method.IsGenericMethod && method.RefKind == RefKind.None && !method.ReturnType.IsRefLikeType
            ? name ?? GeneratedMemberNames.Command(method.Name, task is not null)
            : null;
    }

    /// <summary>Unwraps exactly one layer of asynchronous or observable results.</summary>
    /// <param name="result">The declared return type.</param>
    /// <param name="wrapper">The matching task or stream, if any.</param>
    /// <returns>The command result, or null for a task with no result.</returns>
    private static ITypeSymbol? ResultType(ITypeSymbol result, INamedTypeSymbol? wrapper) =>
        wrapper switch
        {
            null => result,
            { TypeArguments: [var value] } => value,
            _ => null,
        };

    /// <summary>Checks the framework observable interface by its top-level name and arity.</summary>
    /// <param name="type">A return type or implemented interface.</param>
    /// <returns>Whether it is System.IObservable of one element type.</returns>
    private static bool IsStreamInterface(INamedTypeSymbol type) =>
        type is { MetadataName: "IObservable`1", ContainingNamespace: { Name: SystemNamespace, ContainingNamespace.IsGlobalNamespace: true }, ContainingType: null };

    /// <summary>Separates a task's optional trailing cancellation token from the command input.</summary>
    /// <param name="method">The command method.</param>
    /// <param name="isTask">Whether the selected factory can supply a token.</param>
    /// <param name="input">The input type if the method takes one.</param>
    /// <param name="hasToken">Whether cancellation is passed to the method.</param>
    /// <returns>Whether the command can supply the full argument list.</returns>
    private static bool TryReadParameters(IMethodSymbol method, bool isTask, out ITypeSymbol? input, out bool hasToken)
    {
        input = null;
        hasToken = false;
        foreach (var parameter in method.Parameters)
        {
            if (hasToken || parameter.RefKind != RefKind.None || parameter.Type.IsRefLikeType)
            {
                return false;
            }

            if (parameter.Type is
                {
                    MetadataName: "CancellationToken",
                    ContainingType: null,
                    ContainingNamespace: { Name: "Threading", ContainingNamespace: { Name: SystemNamespace, ContainingNamespace.IsGlobalNamespace: true } },
                })
            {
                hasToken = true;
            }
            else if (input is null)
            {
                input = parameter.Type;
            }
            else
            {
                return false;
            }
        }

        return !hasToken || isTask;
    }
}
