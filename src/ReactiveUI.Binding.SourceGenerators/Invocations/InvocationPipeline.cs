// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using ReactiveUI.Binding.SourceGenerators.CodeGeneration;
using ReactiveUI.Binding.SourceGenerators.Models;

namespace ReactiveUI.Binding.SourceGenerators.Invocations;

/// <summary>Wires one API's detected invocations to the emitter that writes its dispatch file.</summary>
/// <remarks>
/// Every API collects its invocations, pairs them with the consumer's language features,
/// and writes one file when the emitter produces anything. Only
/// the emitter and the file name differ, so they are the arguments and the pipeline is written once.
/// </remarks>
internal static class InvocationPipeline
{
    /// <summary>Registers an emitter that reads observation metadata from its property paths.</summary>
    /// <typeparam name="TInvocation">The per-call-site model this API extracts.</typeparam>
    /// <param name="context">The generator initialization context.</param>
    /// <param name="invocations">The detected invocations of this API.</param>
    /// <param name="languageFeatures">The consumer compilation's C# language-feature snapshot.</param>
    /// <param name="hintName">The name of the file the emitter's output is added as.</param>
    /// <param name="emit">Produces the file's text, or null when this API claimed no call site.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Register<TInvocation>(
        in IncrementalGeneratorInitializationContext context,
        IncrementalValuesProvider<TInvocation> invocations,
        IncrementalValueProvider<LanguageFeatures> languageFeatures,
        string hintName,
        Func<TInvocation[], ClassBindingInfo[], LanguageFeatures, string?> emit)
        where TInvocation : IClaimableCallSite =>
        Register(in context, invocations, languageFeatures, hintName, (calls, features) => emit(calls, [], features));

    /// <summary>Registers a pipeline whose emitter reads only the call sites.</summary>
    /// <typeparam name="TInvocation">The per-call-site model this API extracts.</typeparam>
    /// <param name="context">The generator initialization context.</param>
    /// <param name="invocations">The detected invocations of this API.</param>
    /// <param name="languageFeatures">The consumer compilation's C# language-feature snapshot.</param>
    /// <param name="hintName">The name of the file the emitter's output is added as.</param>
    /// <param name="emit">Produces the file's text, or null when this API claimed no call site.</param>
    /// <remarks>
    /// An API that writes to a target it was handed, rather than to a property of an observed type, needs no
    /// notification mechanism and so never asks what the compilation declares.
    /// </remarks>
    internal static void Register<TInvocation>(
        in IncrementalGeneratorInitializationContext context,
        IncrementalValuesProvider<TInvocation> invocations,
        IncrementalValueProvider<LanguageFeatures> languageFeatures,
        string hintName,
        Func<TInvocation[], LanguageFeatures, string?> emit)
        where TInvocation : IClaimableCallSite
    {
        var combined = invocations.Collect().Combine(languageFeatures);

        context.RegisterSourceOutput(
            combined,
            (ctx, data) =>
            {
                var calls = RoslynArray.Unwrap(data.Left);
                var source = HostedCallSiteEmitter.Compose(
                    data.Right.SupportsCallerArgExpr ? calls : DistinctLocations(calls),
                    data.Right,
                    emit);
                if (source is null)
                {
                    return;
                }

                CodeGeneratorHelpers.AddGeneratedSource(ctx, hintName, source, data.Right);
            });
    }

    /// <summary>Eliminates duplicate file-and-line workers without losing conflicting selectors or distinct locations.</summary>
    /// <typeparam name="TInvocation">A value-equatable call-site model including its mapped location.</typeparam>
    /// <param name="calls">The extracted calls for one API.</param>
    /// <returns>The same array when all calls are distinct, or the first occurrence of each call.</returns>
    private static TInvocation[] DistinctLocations<TInvocation>(TInvocation[] calls)
    {
        if (calls.Length < 2)
        {
            return calls;
        }

        var seen = new HashSet<TInvocation>();
        List<TInvocation>? kept = null;
        for (var i = 0; i < calls.Length; i++)
        {
            if (seen.Add(calls[i]))
            {
                kept?.Add(calls[i]);
            }
            else
            {
                kept ??= [with(calls.Length), .. calls.AsSpan(0, i)];
            }
        }

        return kept?.ToArray() ?? calls;
    }
}
