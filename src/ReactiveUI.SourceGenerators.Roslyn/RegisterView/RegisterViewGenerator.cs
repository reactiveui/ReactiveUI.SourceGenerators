// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ReactiveUI.SourceGenerators.CodeGeneration;
using ReactiveUI.SourceGenerators.Extensions;
using ReactiveUI.SourceGenerators.Helpers;
using ReactiveUI.SourceGenerators.Models;

namespace ReactiveUI.SourceGenerators;

/// <summary>Registers the views marked with <c>[RegisterView]</c> in one assembly without runtime reflection.</summary>
/// <remarks>
/// Every assembly that uses the attribute gets its own registration, so an application can reference any number of
/// them. From C# 9, on a framework that has <c>ModuleInitializerAttribute</c>, a module initializer hands the views to
/// ReactiveUI.Binding's <c>DefaultViewLocator</c> and registers them in Splat as <c>IViewFor&lt;T&gt;</c>, so nothing has
/// to be called. Otherwise the assembly gets a builder extension method whose name carries the assembly's name, such as
/// <c>RegisterGeneratedViewsFromMyApp</c>, which registers them in Splat.
/// </remarks>
[Generator(LanguageNames.CSharp)]
public sealed class RegisterViewGenerator : IIncrementalGenerator
{
    /// <summary>The namespace that holds each assembly's module initializer, followed by the assembly's own segments.</summary>
    internal const string ModuleInitializerNamespacePrefix = "ReactiveUI.SourceGenerators.Generated";

    /// <summary>The start of the builder extension method's name, followed by the assembly identifier.</summary>
    internal const string BuilderMethodPrefix = "RegisterGeneratedViewsFrom";

    /// <summary>The start of the builder extension class's name, followed by the assembly identifier.</summary>
    internal const string BuilderClassPrefix = "GeneratedViewRegistrations_";

    /// <summary>The name used for an assembly that has none.</summary>
    private const string AnonymousAssemblyName = "Anonymous";

    /// <summary>The modifiers of every generated member of the module initializer class.</summary>
    private const string PrivateStatic = "private static ";

    /// <summary>The generated type that remembers resolvers without keeping them alive.</summary>
    private const string ResolverTable = "global::System.Runtime.CompilerServices.ConditionalWeakTable<object, object>";

    /// <summary>The metadata name of the attribute that marks a module initializer.</summary>
    private const string ModuleInitializerAttributeMetadataName = "System.Runtime.CompilerServices.ModuleInitializerAttribute";

    /// <summary>The fully qualified generator name written to generated-code attributes.</summary>
    private static readonly string GeneratorName = typeof(RegisterViewGenerator).FullName!;

    /// <summary>The generator assembly version written to generated-code attributes.</summary>
    private static readonly string GeneratorVersion = typeof(RegisterViewGenerator).Assembly.GetName().Version.ToString();

    /// <summary>The <c>GeneratedCode</c> attribute stamped on the generated class.</summary>
    private static readonly string GeneratedCodeAttribute = SourceWriterExtensions.GeneratedCodeAttribute(GeneratorName, GeneratorVersion);

    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var nonGenericViews =
            context.SyntaxProvider
                .ForAttributeWithMetadataName(
                    AttributeDefinitions.RegisterViewAttributeType,
                    static (node, _) => node is ClassDeclarationSyntax,
                    static (ctx, token) => ExtractRegistrations(in ctx, isGeneric: false, token))
                .SelectMany(static (items, _) => items);

        var genericViews =
            context.SyntaxProvider
                .ForAttributeWithMetadataName(
                    AttributeDefinitions.RegisterViewGenericAttributeType,
                    static (node, _) => node is ClassDeclarationSyntax,
                    static (ctx, token) => ExtractRegistrations(in ctx, isGeneric: true, token))
                .SelectMany(static (items, _) => items);

        var allViews = nonGenericViews
            .Collect()
            .Combine(genericViews.Collect())
            .Select(static (pair, _) => MergeAndSort(pair.Left, pair.Right))
            .WithTrackingName(TrackingNames.RegisteredViews);

        // The compilation changes on every edit, and reading the target means several type lookups. Most projects mark
        // no view, so the target is read only when there is something to register.
        var target = allViews.Combine(context.CompilationProvider).Select(static (input, token) =>
        {
            token.ThrowIfCancellationRequested();
            return input.Left.IsEmpty ? (RegisterViewTarget?)null : GetTarget(input.Right);
        });

        var unmarkedViews = context.SyntaxProvider
            .CreateSyntaxProvider(
                static (node, _) => node is ClassDeclarationSyntax { BaseList: not null },
                static (ctx, token) => UnmarkedViewInfo.From(
                    ctx.SemanticModel.GetDeclaredSymbol((ClassDeclarationSyntax)ctx.Node, token)!,
                    ctx.SemanticModel.Compilation,
                    token))
            .Where(static view => view is not null)
            .Select(static (view, _) => view!)
            .Collect()
            .Select(static (views, _) => EquatableArray<UnmarkedViewInfo>.FromRoslyn(views));

        context.RegisterSourceOutput(
            allViews.Combine(target).Combine(unmarkedViews),
            static (spc, input) =>
            {
                if (input.Left.Right is not { } registration)
                {
                    return;
                }

                spc.AddSource(
                    "GeneratedViewRegistrations.g.cs",
                    registration.RegistersOnModuleLoad
                        ? GenerateModuleInitializerSource(DispatchedViews(input.Left.Left, input.Right), registration)
                        : GenerateBuilderSource(input.Left.Left, registration));
            });
    }

    /// <summary>Decides how a compilation's views are registered and names the assembly's own generated members.</summary>
    /// <param name="compilation">The compilation, which is C#: the generator runs only in the C# compiler.</param>
    /// <returns>The registration target.</returns>
    internal static RegisterViewTarget GetTarget(Compilation compilation)
    {
        var assemblyName = string.IsNullOrWhiteSpace(compilation.AssemblyName) ? AnonymousAssemblyName : compilation.AssemblyName!;
        return new(
            compilation.GetReactiveUiIntegration(),
            CanRegisterOnModuleLoad(compilation),
            ((CSharpCompilation)compilation).LanguageVersion >= LanguageVersion.CSharp8,
            ToNamespaceSegments(assemblyName),
            ToIdentifier(assemblyName));
    }

    /// <summary>Determines whether a module initializer can hand the views to the view locator.</summary>
    /// <param name="compilation">The compilation.</param>
    /// <returns>
    /// <see langword="true"/> from C# 9 when <c>ModuleInitializerAttribute</c> is accessible and the view locator takes
    /// generated dispatch functions.
    /// </returns>
    /// <remarks>
    /// .NET 5 and later declare the attribute. On .NET Framework it exists only when the project declares a polyfill,
    /// so those projects use the builder extension method instead.
    /// </remarks>
    internal static bool CanRegisterOnModuleLoad(Compilation compilation)
    {
        if (compilation is not CSharpCompilation { LanguageVersion: >= LanguageVersion.CSharp9 }
            || compilation.GetTypeByMetadataName(ModuleInitializerAttributeMetadataName) is not { } attribute
            || !compilation.IsSymbolAccessibleWithin(attribute, compilation.Assembly))
        {
            return false;
        }

        return compilation.GetTypeByMetadataName($"{ViewApiRules.GetViewNamespace(compilation)}.DefaultViewLocator") is { } locator
            && !locator.GetMembers("SetGeneratedViewDispatch").IsEmpty
            && !locator.GetMembers("GetRegisteredView").IsEmpty;
    }

    /// <summary>Renders an assembly name as namespace segments.</summary>
    /// <param name="assemblyName">The assembly name.</param>
    /// <returns>Dot-separated identifier segments.</returns>
    /// <remarks>Dots stay separators, so <c>My.App</c> and <c>My_App</c> get different namespaces.</remarks>
    internal static string ToNamespaceSegments(string assemblyName)
    {
        var segments = assemblyName.Split('.');
        var builder = new PooledStringBuilder(assemblyName.Length + segments.Length);
        for (var i = 0; i < segments.Length; i++)
        {
            if (i > 0)
            {
                _ = builder.Append('.');
            }

            AppendIdentifierCharacters(builder, segments[i], escapeKeyword: true);
        }

        return builder.ToStringAndReturn();
    }

    /// <summary>Renders an assembly name as the part of one identifier that follows a fixed prefix.</summary>
    /// <param name="assemblyName">The assembly name.</param>
    /// <returns>The name with every character that cannot appear in an identifier replaced by an underscore.</returns>
    /// <remarks>
    /// The result always follows <see cref="BuilderMethodPrefix"/> or <see cref="BuilderClassPrefix"/>, so it may start
    /// with a digit and never needs keyword escaping.
    /// </remarks>
    internal static string ToIdentifier(string assemblyName)
    {
        var builder = new PooledStringBuilder(assemblyName.Length);
        AppendIdentifierCharacters(builder, assemblyName, escapeKeyword: false);
        return builder.ToStringAndReturn();
    }

    /// <summary>Appends a name with every character that cannot appear in an identifier replaced by an underscore.</summary>
    /// <param name="builder">The builder to append to.</param>
    /// <param name="name">The name.</param>
    /// <param name="escapeKeyword">Whether the result stands alone, so it must not be empty, start with a digit or be a keyword.</param>
    private static void AppendIdentifierCharacters(PooledStringBuilder builder, string name, bool escapeKeyword)
    {
        if (escapeKeyword
            && (name.Length == 0 || (!char.IsLetter(name[0]) && name[0] != '_') || SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None))
        {
            _ = builder.Append('_');
        }

        foreach (var character in name)
        {
            _ = builder.Append(char.IsLetterOrDigit(character) || character == '_' ? character : '_');
        }
    }

    /// <summary>Extracts view registration entries from an attributed view class.</summary>
    /// <param name="context">The generator attribute syntax context.</param>
    /// <param name="isGeneric">Whether the attribute matched was the generic <c>RegisterViewAttribute&lt;TViewModel&gt;</c>.</param>
    /// <param name="token">The cancellation token.</param>
    /// <returns>The extracted registration entries.</returns>
    private static EquatableArray<RegisteredViewInfo> ExtractRegistrations(
        in GeneratorAttributeSyntaxContext context,
        bool isGeneric,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        var classSymbol = (INamedTypeSymbol)context.TargetSymbol;
        if (classSymbol.IsAbstract || !classSymbol.TypeParameters.IsEmpty)
        {
            return default;
        }

        var viewTypeName = classSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        using var builder = ArrayBuilder<RegisteredViewInfo>.Rent();

        foreach (var attribute in context.Attributes)
        {
            token.ThrowIfCancellationRequested();

            if (TryCreateRegistration(classSymbol, viewTypeName, attribute, isGeneric) is { } registration)
            {
                builder.Add(registration);
            }
        }

        return builder.ToEquatableArray();
    }

    /// <summary>Creates a single registration entry from an attribute application.</summary>
    /// <param name="classSymbol">The view class symbol.</param>
    /// <param name="viewTypeName">The fully qualified view type name.</param>
    /// <param name="attribute">The attribute data.</param>
    /// <param name="isGeneric">Whether the attribute is generic.</param>
    /// <returns>The registration info, or <see langword="null"/> if the view model type could not be determined.</returns>
    private static RegisteredViewInfo? TryCreateRegistration(
        INamedTypeSymbol classSymbol,
        string viewTypeName,
        AttributeData attribute,
        bool isGeneric)
    {
        var viewModel = isGeneric
            ? GetGenericViewModelType(attribute)
            : InferViewModelType(classSymbol);

        if (viewModel is null)
        {
            return null;
        }

        string? contract = null;
        var isSingleton = false;

        foreach (var named in attribute.NamedArguments)
        {
            if (named.Key == "Contract" && named.Value.Value is string contractValue)
            {
                contract = contractValue;
            }
            else if (named.Key == "IsSingleton" && named.Value.Value is bool singletonValue)
            {
                isSingleton = singletonValue;
            }
        }

        return new(viewTypeName, viewModel.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), contract, isSingleton)
        { Specificity = UnmarkedViewInfo.SpecificityOf(viewModel) };
    }

    /// <summary>Gets the view model type from <c>RegisterViewAttribute&lt;TViewModel&gt;</c>.</summary>
    /// <param name="attribute">The attribute data.</param>
    /// <returns>The view model type.</returns>
    /// <remarks>The attribute was matched by its generic metadata name, so its class exists and has one type argument.</remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ITypeSymbol GetGenericViewModelType(AttributeData attribute) =>
        attribute.AttributeClass!.TypeArguments[0];

    /// <summary>Infers the view model type from an implemented <c>IViewFor&lt;T&gt;</c> interface or <c>[IViewFor&lt;T&gt;]</c> attribute.</summary>
    /// <param name="classSymbol">The view class symbol.</param>
    /// <returns>The view model type, or <see langword="null"/>.</returns>
    private static ITypeSymbol? InferViewModelType(INamedTypeSymbol classSymbol)
    {
        foreach (var iface in classSymbol.AllInterfaces)
        {
            if (iface.Name == "IViewFor" && iface.TypeArguments.Length == 1)
            {
                return iface.TypeArguments[0];
            }
        }

        foreach (var attr in classSymbol.GetAttributes())
        {
            if (attr.AttributeClass is { Name: "IViewForAttribute", TypeArguments.Length: 1 } attrClass)
            {
                return attrClass.TypeArguments[0];
            }
        }

        return null;
    }

    /// <summary>Merges and deterministically sorts all extracted view registrations.</summary>
    /// <param name="left">Registrations from non-generic <c>[RegisterView]</c>.</param>
    /// <param name="right">Registrations from generic <c>[RegisterView&lt;T&gt;]</c>.</param>
    /// <returns>A sorted, value-equatable list of registrations.</returns>
    private static EquatableArray<RegisteredViewInfo> MergeAndSort(
        ImmutableArray<RegisteredViewInfo> left,
        ImmutableArray<RegisteredViewInfo> right)
    {
        if (left.IsEmpty && right.IsEmpty)
        {
            return default;
        }

        var list = new List<RegisteredViewInfo>(left.Length + right.Length);
        list.AddRange(left);
        list.AddRange(right);
        list.Sort(static (a, b) =>
        {
            var cmp = string.CompareOrdinal(a.ViewTypeName, b.ViewTypeName);
            if (cmp != 0)
            {
                return cmp;
            }

            cmp = string.CompareOrdinal(a.ViewModelTypeName, b.ViewModelTypeName);
            return cmp != 0 ? cmp : string.CompareOrdinal(a.Contract, b.Contract);
        });

        using var builder = ArrayBuilder<RegisteredViewInfo>.Rent();
        foreach (var item in list)
        {
            builder.Add(item);
        }

        return builder.ToEquatableArray();
    }

    /// <summary>
    /// Adds to the marked views the unmarked ones whose view model derives from a marked view's. The view locator asks
    /// this assembly's lookups in no fixed order, so without them a marked base view could answer for a derived view model.
    /// </summary>
    /// <param name="marked">The marked views.</param>
    /// <param name="unmarked">The views without <c>[RegisterView]</c>.</param>
    /// <returns>The marked views followed by the unmarked ones that are needed.</returns>
    private static EquatableArray<RegisteredViewInfo> DispatchedViews(
        EquatableArray<RegisteredViewInfo> marked,
        EquatableArray<UnmarkedViewInfo> unmarked)
    {
        var views = new List<RegisteredViewInfo>(marked.AsSpan().ToArray());
        var claimed = new HashSet<ViewKey>();
        var bases = new HashSet<ViewKey>();
        foreach (var view in views)
        {
            var key = new ViewKey(view.ViewModelTypeName, view.Contract);
            _ = claimed.Add(key);
            _ = bases.Add(key);
        }

        foreach (var candidate in unmarked.AsSpan())
        {
            if (DerivesFromAny(candidate, bases) && claimed.Add(new(candidate.View.ViewModelTypeName, candidate.View.Contract)))
            {
                views.Add(candidate.View);
            }
        }

        return new(views.ToArray());
    }

    /// <summary>Checks whether a view's view model derives from one a marked view serves under the same contract.</summary>
    /// <param name="candidate">The view without <c>[RegisterView]</c>.</param>
    /// <param name="bases">The view models and contracts of the marked views.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    private static bool DerivesFromAny(UnmarkedViewInfo candidate, HashSet<ViewKey> bases)
    {
        foreach (var supertype in candidate.ViewModelSupertypes.AsSpan())
        {
            if (bases.Contains(new(supertype, candidate.View.Contract)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Orders the dispatch branches, the most derived view model first. Of two views for one view model and contract,
    /// only the last is kept, as the last registration wins in Splat.
    /// </summary>
    /// <param name="views">The dispatched views.</param>
    /// <returns>The indexes of the views, in branch order.</returns>
    private static List<int> BranchOrder(ReadOnlySpan<RegisteredViewInfo> views)
    {
        var last = new Dictionary<ViewKey, int>(views.Length);
        for (var i = 0; i < views.Length; i++)
        {
            last[new(views[i].ViewModelTypeName, views[i].Contract)] = i;
        }

        var order = new List<int>(last.Values);
        var specificity = new int[views.Length];
        for (var i = 0; i < views.Length; i++)
        {
            specificity[i] = views[i].Specificity;
        }

        order.Sort((left, right) => specificity[left] == specificity[right]
            ? left.CompareTo(right)
            : specificity[right].CompareTo(specificity[left]));
        return order;
    }

    /// <summary>Generates the module initializer that registers this assembly's views.</summary>
    /// <param name="views">The collected view registrations.</param>
    /// <param name="target">The registration target.</param>
    /// <returns>The generated C# source.</returns>
    /// <remarks>
    /// <para>
    /// The class is internal and sits in a namespace named after the assembly, so no other assembly declares the same
    /// type, even one granted <c>InternalsVisibleTo</c>. Each view asks the service locator first, so a view registered
    /// there after the generated one replaces it.
    /// </para>
    /// <para>
    /// A module initializer runs before the application configures Splat, or long after when an assembly loads late.
    /// Registering through <c>RegisterResolverCallbackChanged</c> covers the current resolver and every one set later.
    /// That callback does not run while notifications are suppressed, so the initializer registers directly then.
    /// </para>
    /// <para>
    /// The last registration wins, as in Splat. The callback also runs when a resolver is set again or a resolver scope
    /// ends, so each assembly remembers the resolvers it has registered in. Registering again would put the generated
    /// view above one the application registered since.
    /// </para>
    /// </remarks>
    private static string GenerateModuleInitializerSource(EquatableArray<RegisteredViewInfo> views, in RegisterViewTarget target)
    {
        var viewNamespace = target.Integration.ViewNamespace;
        var locator = $"{viewNamespace}.DefaultViewLocator";

        var writer = SourceWriter.Rent();
        _ = writer.AutoGenerated()
            .DisableWarningsEnableNullable()
            .BlankLine();

        var depth = writer.OpenNamespace($"{ModuleInitializerNamespacePrefix}.{target.AssemblyNamespace}");
        _ = writer.Summary("Hands the views marked with [RegisterView] in this assembly to the view locator when the assembly loads.")
            .Line(GeneratedCodeAttribute)
            .Line(SourceWriterExtensions.ExcludeFromCodeCoverageAttribute)
            .Line("internal static class GeneratedViewRegistrations")
            .OpenBlock();

        var span = views.AsSpan();
        for (var i = 0; i < span.Length; i++)
        {
            if (span[i] is { IsSingleton: true, CanConstruct: true })
            {
                _ = writer.Append(PrivateStatic).Append(span[i].ViewTypeName).Append("? __singletonView_").Append(i).EndStatement()
                    .BlankLine();
            }
        }

        AppendModuleInitializer(writer, locator);
        AppendServiceRegistrations(writer, span, viewNamespace);

        for (var i = 0; i < span.Length; i++)
        {
            if (span[i] is { IsSingleton: true, CanConstruct: true })
            {
                AppendSingletonAccessor(writer, span[i], i);
            }
        }

        _ = writer.Summary("Resolves the view registered for a view model and contract.")
            .Append(PrivateStatic).Append(viewNamespace).Line(".IViewFor? ResolveView(object instance, string contract)")
            .OpenBlock();

        foreach (var i in BranchOrder(span))
        {
            AppendResolverBranch(writer, span[i], i, locator);
        }

        _ = writer.Line("return null;")
            .CloseBlock()
            .CloseBlock()
            .CloseBlocks(depth)
            .RestoreNullableAndWarnings();

        return writer.ToStringAndReturn();
    }

    /// <summary>Writes the branch of the dispatch function that resolves one view.</summary>
    /// <param name="writer">The writer, inside the dispatch function's body; left at the same level.</param>
    /// <param name="view">The view registration.</param>
    /// <param name="index">The registration's index, which names its singleton field.</param>
    /// <param name="locator">The fully qualified view locator type.</param>
    private static void AppendResolverBranch(SourceWriter writer, RegisteredViewInfo view, int index, string locator)
    {
        // A view with no contract answers only a request with no contract, so a contract no view claims falls
        // through to the locator's other lookups.
        _ = writer.Append("if (instance is ").Append(view.ViewModelTypeName).Append(" && ");
        _ = view.Contract is null
            ? writer.Line("contract.Length == 0)")
            : writer.Append("contract == ").Append(SymbolDisplay.FormatLiteral(view.Contract, quote: true)).Line(")");
        _ = writer.OpenBlock()
            .Append("var view = ").Append(locator).Append(".GetRegisteredView<").Append(view.ViewModelTypeName).Line(">(contract);")
            .Line("if (view != null)")
            .OpenBlock()
            .Line("return view;")
            .CloseBlock()
            .BlankLine();

        AppendNewView(writer, view, index, locator);
        _ = writer.CloseBlock()
            .BlankLine();
    }

    /// <summary>
    /// Writes the return of a view the service locator did not hold. A view the dispatch cannot construct returns
    /// nothing, so the request falls through to the view of a base view model.
    /// </summary>
    /// <param name="writer">The writer, inside the branch that matched the view.</param>
    /// <param name="view">The view registration.</param>
    /// <param name="index">The registration's index, which names its singleton accessor.</param>
    /// <param name="locator">The fully qualified view locator type.</param>
    private static void AppendNewView(SourceWriter writer, RegisteredViewInfo view, int index, string locator)
    {
        if (!view.CanConstruct)
        {
            return;
        }

        _ = writer.Append("return ");
        if (view.IsDeclaredByAttribute)
        {
            _ = writer.Append("(object)");
        }

        _ = view.IsSingleton
            ? writer.Append("GetSingletonView_").Append(index).Append("()")
            : writer.Append("new ").Append(view.ViewTypeName).Append("()");
        if (view.IsDeclaredByAttribute)
        {
            _ = writer.Append(" as ").Append(locator, 0, locator.Length - "DefaultViewLocator".Length).Append("IViewFor");
        }

        _ = writer.EndStatement();
    }

    /// <summary>Writes the module initializer and the table of resolvers it has registered in.</summary>
    /// <param name="writer">The writer, at the class's member level.</param>
    /// <param name="locator">The fully qualified view locator type.</param>
    private static void AppendModuleInitializer(SourceWriter writer, string locator) =>
        _ = writer.Summary("The resolvers that hold this assembly's views.")
            .Append(PrivateStatic).Append("readonly ").Append(ResolverTable).Line(" RegisteredResolvers =")
            .Indent()
            .Append("new ").Append(ResolverTable).Line("();")
            .Outdent()
            .BlankLine()
            .Summary("Registers this assembly's views with the view locator and the service locator.")
            .Line("[global::System.Runtime.CompilerServices.ModuleInitializer]")
            .Line("internal static void RegisterViews()")
            .OpenBlock()
            .Append(locator).Line(".SetGeneratedViewDispatch(ResolveView);")
            .Line("global::Splat.AppLocator.RegisterResolverCallbackChanged(RegisterServices);")
            .Line("if (!global::Splat.AppLocator.AreResolverCallbackChangedNotificationsEnabled())")
            .OpenBlock()
            .Line("RegisterServices();")
            .CloseBlock()
            .CloseBlock()
            .BlankLine();

    /// <summary>Writes the method that registers the views in the current Splat resolver.</summary>
    /// <param name="writer">The writer, at the class's member level.</param>
    /// <param name="views">The view registrations.</param>
    /// <param name="viewNamespace">The fully qualified namespace of <c>IViewFor&lt;T&gt;</c>.</param>
    /// <remarks>
    /// A view is converted through <see cref="object"/> because <c>[RegisterView&lt;T&gt;]</c> does not require the view
    /// to implement <c>IViewFor&lt;T&gt;</c>.
    /// </remarks>
    private static void AppendServiceRegistrations(SourceWriter writer, ReadOnlySpan<RegisteredViewInfo> views, string viewNamespace)
    {
        _ = writer.Summary("Registers the views in the current service locator.")
            .Line("private static void RegisterServices()")
            .OpenBlock()
            .Line("var resolver = global::Splat.AppLocator.CurrentMutable;")
            .Line("lock (RegisteredResolvers)")
            .OpenBlock()
            .Line("object registered;")
            .Line("if (RegisteredResolvers.TryGetValue(resolver, out registered))")
            .OpenBlock()
            .Line("return;")
            .CloseBlock()
            .BlankLine()
            .Line("RegisteredResolvers.Add(resolver, resolver);")
            .CloseBlock()
            .BlankLine()
            .Line("try")
            .OpenBlock();

        for (var i = 0; i < views.Length; i++)
        {
            var view = views[i];
            if (view.IsUnmarked)
            {
                continue;
            }

            var service = $"{viewNamespace}.IViewFor<{view.ViewModelTypeName}>";
            var contract = view.Contract is null ? null : SymbolDisplay.FormatLiteral(view.Contract, quote: true);

            _ = writer.Append("resolver.").Append(view.IsSingleton ? "RegisterLazySingleton" : "Register")
                .Append('<').Append(service).Append(">(static () => (object)");
            _ = view.IsSingleton
                ? writer.Append("GetSingletonView_").Append(i).Append("()")
                : writer.Append("new ").Append(view.ViewTypeName).Append("()");
            _ = writer.Append(" as ").Append(service);
            if (contract is not null)
            {
                _ = writer.Append(", ").Append(contract);
            }

            _ = writer.Line(");");
        }

        _ = writer.CloseBlock()
            .Line("catch (global::System.InvalidOperationException)")
            .OpenBlock()
            .Line("// A container that is already built takes no more registrations. The view locator still creates these views.")
            .CloseBlock()
            .CloseBlock()
            .BlankLine();
    }

    /// <summary>Writes the method that creates a singleton view once, for both locators to share.</summary>
    /// <param name="writer">The writer, at the class's member level.</param>
    /// <param name="view">The view registration.</param>
    /// <param name="index">The registration's index, which names the field and the method.</param>
    private static void AppendSingletonAccessor(SourceWriter writer, RegisteredViewInfo view, int index) =>
        _ = writer.Summary("Creates the single instance of a view on first use.")
            .Append(PrivateStatic).Append(view.ViewTypeName).Append(" GetSingletonView_").Append(index).Line("()")
            .OpenBlock()
            .Append("if (__singletonView_").Append(index).Line(" == null)")
            .OpenBlock()
            .Append("global::System.Threading.Interlocked.CompareExchange(ref __singletonView_").Append(index)
            .Append(", new ").Append(view.ViewTypeName).Line("(), null);")
            .CloseBlock()
            .BlankLine()
            .Append("return __singletonView_").Append(index).EndStatement()
            .CloseBlock()
            .BlankLine();

    /// <summary>Generates the builder extension method that registers this assembly's views.</summary>
    /// <param name="views">The collected view registrations.</param>
    /// <param name="target">The registration target.</param>
    /// <returns>The generated C# source.</returns>
    /// <remarks>
    /// The class and method names carry the assembly's name. The class sits in the builder's namespace so the method is
    /// found without a <c>using</c>, and an application calls one method per assembly without an ambiguous call.
    /// </remarks>
    private static string GenerateBuilderSource(EquatableArray<RegisteredViewInfo> views, in RegisterViewTarget target)
    {
        var integration = target.Integration;
        var builderNamespace = $"{integration.DeclarationNamespace}.Builder";
        var builderInterface = $"{integration.Namespace}.Builder.IReactiveUIBuilder";

        // The builder is the route below C# 9, which reaches C# 7.3: no #nullable there.
        var writer = SourceWriter.Rent();
        _ = writer.AutoGenerated()
            .DisableWarningsEnableNullable(target.SupportsNullable)
            .BlankLine();

        var depth = writer.OpenNamespace(builderNamespace);
        _ = writer.Summary("Compile-time view registration extensions generated for types marked with [RegisterView].")
            .Line(GeneratedCodeAttribute)
            .Line(SourceWriterExtensions.ExcludeFromCodeCoverageAttribute)
            .Append("public static class ").Append(BuilderClassPrefix).Line(target.AssemblyIdentifier)
            .OpenBlock()
            .Summary("Registers all views marked with [RegisterView] in this assembly without runtime reflection.")
            .Append("public static ").Append(builderInterface).Append(' ').Append(BuilderMethodPrefix).Append(target.AssemblyIdentifier)
            .Append("(this ").Append(builderInterface).Line(" builder)")
            .OpenBlock()
            .Line("if (builder is null)")
            .OpenBlock()
            .Line("throw new global::System.ArgumentNullException(nameof(builder));")
            .CloseBlock()
            .BlankLine();

        var span = views.AsSpan();
        for (var i = 0; i < span.Length; i++)
        {
            var view = span[i];
            if (view.Contract is null)
            {
                var methodName = view.IsSingleton ? "RegisterSingletonView" : "RegisterView";
                _ = writer.Append("builder.").Append(methodName)
                    .Append('<').Append(view.ViewTypeName).Append(", ").Append(view.ViewModelTypeName).Line(">();");
            }
            else
            {
                // The lambdas capture nothing, so the compiler caches them without the C# 9 'static' modifier, and the
                // builder method is the route taken below C# 9.
                var registerMethod = view.IsSingleton ? "RegisterLazySingleton" : "Register";
                _ = writer.Append("builder.WithRegistration(resolver => resolver.")
                    .Append(registerMethod)
                    .Append('<').Append(integration.ViewNamespace).Append(".IViewFor<").Append(view.ViewModelTypeName).Append(">>(")
                    .Append("() => new ").Append(view.ViewTypeName).Append("(), ")
                    .Append(SymbolDisplay.FormatLiteral(view.Contract, quote: true)).Line("));");
            }
        }

        _ = writer.BlankLine()
            .Line("return builder;")
            .CloseBlock()
            .CloseBlock()
            .CloseBlocks(depth)
            .RestoreNullableAndWarnings(target.SupportsNullable);

        return writer.ToStringAndReturn();
    }

    /// <summary>One view model under one contract.</summary>
    /// <param name="ViewModelTypeName">The fully qualified view model type.</param>
    /// <param name="Contract">The contract, or <see langword="null"/> for none.</param>
    private readonly record struct ViewKey(string ViewModelTypeName, string? Contract);
}
