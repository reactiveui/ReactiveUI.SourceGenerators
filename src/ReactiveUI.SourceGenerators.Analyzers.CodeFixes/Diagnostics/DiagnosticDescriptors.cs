// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;

namespace ReactiveUI.SourceGenerators.CodeFixers.Diagnostics;

/// <summary>A container for all <see cref="DiagnosticDescriptor"/> instances for errors reported by analyzers in this project.</summary>
internal static class DiagnosticDescriptors
{
    /// <summary>Writing to the backing field skips ReactiveUI's change notifications.</summary>
    internal static readonly DiagnosticDescriptor ReactiveFieldWriteRule = new(
        id: "RXUISG0027",
        title: "Write through the reactive property",
        messageFormat: "Writing to '{0}' skips change notifications. Assign to '{1}' to notify subscribers.",
        category: typeof(ReactiveFieldAnalyzer).FullName,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <summary>Offers a declaration fix on hosts with partial property support.</summary>
    internal static readonly DiagnosticDescriptor ReactiveFieldToPartialPropertyRule = new(
        id: "RXUISG0028",
        title: "Declare the reactive property in source",
        messageFormat: "Use a partial property for '{0}' to expose the property to other source generators",
        category: typeof(ReactiveFieldAnalyzer).FullName,
        defaultSeverity: DiagnosticSeverity.Hidden,
        isEnabledByDefault: true);

    /// <summary>The property to field rule.</summary>
    internal static readonly DiagnosticDescriptor PropertyToReactiveFieldRule = new(
        id: "RXUISG0016",
        title: "Property can be a `[Reactive]` property",
        messageFormat: "Replace the property with a INPC Reactive Property for ReactiveUI",
        category: typeof(PropertyToReactiveFieldAnalyzer).FullName,
        defaultSeverity: DiagnosticSeverity.Info,
        isEnabledByDefault: true,
        description: "Used to create a Read Write INPC Reactive Property for ReactiveUI, annotated with `[Reactive]`.",
        helpLinkUri: "https://www.reactiveui.net/docs/handbook/view-models/boilerplate-code.html");

    /// <summary>A <c>[ReactiveCommand]</c> method cannot be called by a command factory.</summary>
    internal static readonly DiagnosticDescriptor InvalidReactiveCommandMethodSignatureRule = new(
        id: "RXUISG0002",
        title: "Invalid [ReactiveCommand] method signature",
        messageFormat: "'{0}' must be non-generic and use ordinary by-value types for its result and optional input. An asynchronous command may take a final CancellationToken.",
        category: typeof(ReactiveCommandAnalyzer).FullName,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Only an asynchronous command can supply a cancellation token. It must be the last parameter.",
        helpLinkUri: "https://www.reactiveui.net/docs/handbook/view-models/boilerplate-code.html");

    /// <summary>A <c>[ReactiveCommand]</c> method is <c>async void</c>.</summary>
    internal static readonly DiagnosticDescriptor AsyncVoidReactiveCommandMethodRule = new(
        id: "RXUISG0008",
        title: "[ReactiveCommand] method is async void",
        messageFormat: "`{0}` is async void, so the command cannot await it or observe its exceptions; return Task instead",
        category: typeof(ReactiveCommandAnalyzer).FullName,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "A command generated from an async void method completes before the method does, and its exceptions escape the command.",
        helpLinkUri: "https://www.reactiveui.net/docs/handbook/view-models/boilerplate-code.html");

    /// <summary>A <c>[ReactiveCommand]</c> scheduler name does not resolve to a scheduler.</summary>
    internal static readonly DiagnosticDescriptor UnresolvedReactiveCommandSchedulerRule = new(
        id: "RXUISG0021",
        title: "[ReactiveCommand] scheduler does not resolve",
        messageFormat: "`{0}` = \"{1}\" does not name a scheduler the command can use, so the command is generated without it",
        category: typeof(ReactiveCommandAnalyzer).FullName,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A scheduler is a field, property or parameterless method of the command's type, or a static one elsewhere "
            + "such as RxSchedulers.MainThreadScheduler, whose type is the scheduler type ReactiveUI's commands take.",
        helpLinkUri: "https://www.reactiveui.net/docs/handbook/view-models/boilerplate-code.html");

    /// <summary>A command condition cannot be observed.</summary>
    internal static readonly DiagnosticDescriptor InvalidCommandConditionRule = new(
        id: "RXUISG0024",
        title: "Invalid command condition",
        messageFormat: "'{0}' must identify one accessible IObservable<bool> field, property or parameterless method, or an observable bool property",
        category: typeof(ReactiveCommandAnalyzer).FullName,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>A command would introduce a member that is already declared.</summary>
    internal static readonly DiagnosticDescriptor CommandNameCollisionRule = new(
        id: "RXUISG0025",
        title: "Conflicting command member",
        messageFormat: "The command for '{0}' conflicts with '{1}'. Choose a unique Name on [ReactiveCommand].",
        category: typeof(ReactiveCommandAnalyzer).FullName,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>A command name override is not a valid identifier.</summary>
    internal static readonly DiagnosticDescriptor InvalidCommandNameRule = new(
        id: "RXUISG0026",
        title: "Invalid command property name",
        messageFormat: "'{0}' must be a valid C# property name",
        category: typeof(ReactiveCommandAnalyzer).FullName,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>A WinForms host follows its properties without ReactiveUI.Binding's <c>ObservedProperty</c>.</summary>
    internal static readonly DiagnosticDescriptor ControlHostWithoutObservedPropertyRule = new(
        id: "RXUISG0022",
        title: "WinForms host follows its properties without ObservedProperty",
        messageFormat: "`{0}` follows its own properties through PropertyChanged; with ReactiveUI.Binding {1} or later it would follow them with WhenAnyValue semantics",
        category: typeof(ControlHostAnalyzer).FullName,
        defaultSeverity: DiagnosticSeverity.Info,
        isEnabledByDefault: true,
        description: "The [RoutedControlHost] and [ViewModelControlHost] hosts use ReactiveUI.Binding's ObservedProperty when the referenced ReactiveUI.Binding has it.",
        helpLinkUri: "https://www.reactiveui.net/docs/handbook/view-models/boilerplate-code.html");

    /// <summary>A dependent notification must name a readable instance property.</summary>
    internal static readonly DiagnosticDescriptor InvalidReactiveDependencyRule = new(
        id: "RXUISG0023",
        title: "Invalid dependent property",
        messageFormat: "'{0}' must name a readable instance property on '{1}'",
        category: typeof(ReactiveAttributeMisuseAnalyzer).FullName,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>The `[Reactive]` attribute was used on a property, but required `partial` modifiers are missing.</summary>
    internal static readonly DiagnosticDescriptor ReactiveAttributeRequiresPartialRule = new(
        id: "RXUISG0020",
        title: "[Reactive] requires partial property and containing type",
        messageFormat: "`[Reactive]` requires the property to be `partial` and the containing type to be partial so source generation can run",
        category: typeof(ReactiveAttributeMisuseAnalyzer).FullName,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Warns when `[Reactive]` is placed on a property or type that is not `partial`.",
        helpLinkUri: "https://www.reactiveui.net/docs/handbook/view-models/boilerplate-code.html");

    /// <summary>A view names one contract on [RegisterView] and another on [ViewContract].</summary>
    internal static readonly DiagnosticDescriptor ViewContractsDisagreeRule = new(
        id: "RXUISG0029",
        title: "View registration attributes disagree",
        messageFormat: "'{0}' is registered for '{1}' {2} by [RegisterView] and under the contract '{3}' by [ViewContract], so it answers both. Give both the same contract, or remove one.",
        category: typeof(ViewRegistrationAnalyzer).FullName,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: "https://www.reactiveui.net/docs/handbook/view-models/boilerplate-code.html");

    /// <summary>[RegisterView] does not keep the single instance [SingleInstanceView] asks for.</summary>
    internal static readonly DiagnosticDescriptor ViewSingletonIgnoredRule = new(
        id: "RXUISG0029",
        title: "View registration attributes disagree",
        messageFormat: "'{0}' has [SingleInstanceView], but [RegisterView] for '{1}' {2} creates a new view for each request. Set IsSingleton = true, or remove [SingleInstanceView].",
        category: typeof(ViewRegistrationAnalyzer).FullName,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: "https://www.reactiveui.net/docs/handbook/view-models/boilerplate-code.html");

    /// <summary>[ExcludeFromViewRegistration] has no effect on a view [RegisterView] registers with no contract.</summary>
    internal static readonly DiagnosticDescriptor ViewExclusionIgnoredRule = new(
        id: "RXUISG0029",
        title: "View registration attributes disagree",
        messageFormat: "[ExcludeFromViewRegistration] does not stop [RegisterView]: '{0}' is still registered for '{1}' {2}. Remove one of the two attributes.",
        category: typeof(ViewRegistrationAnalyzer).FullName,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: "https://www.reactiveui.net/docs/handbook/view-models/boilerplate-code.html");

    /// <summary>Two [RegisterView] attributes disagree about IsSingleton.</summary>
    internal static readonly DiagnosticDescriptor ViewRegisteredTwiceRule = new(
        id: "RXUISG0029",
        title: "View registration attributes disagree",
        messageFormat: "'{0}' is registered for '{1}' {2} both as a singleton and as a new view for each request. Keep one of the two [RegisterView] attributes.",
        category: typeof(ViewRegistrationAnalyzer).FullName,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: "https://www.reactiveui.net/docs/handbook/view-models/boilerplate-code.html");

    /// <summary>[RegisterView] without a type argument on a view of several view models.</summary>
    internal static readonly DiagnosticDescriptor AmbiguousViewModelRule = new(
        id: "RXUISG0030",
        title: "[RegisterView] view model is ambiguous",
        messageFormat: "'{0}' is a view for both '{1}' and '{2}', and [RegisterView] registers it for '{1}' only. Use [RegisterView<TViewModel>] for each view model it serves.",
        category: typeof(ViewRegistrationAnalyzer).FullName,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: "https://www.reactiveui.net/docs/handbook/view-models/boilerplate-code.html");
}
