// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using SGReactiveUI.SourceGenerators.Execute.Nested1;
using SGReactiveUI.SourceGenerators.Execute.Nested2;
using Splat;
using ReactiveViewFor1 = ReactiveUI.Binding.Reactive.IViewFor<SGReactiveUI.SourceGenerators.Execute.Nested1.Nested1ViewModel>;
using ReactiveViewFor2 = ReactiveUI.Binding.Reactive.IViewFor<SGReactiveUI.SourceGenerators.Execute.Nested2.Nested2ViewModel>;
using ReactiveViewLocator = ReactiveUI.Binding.Reactive.DefaultViewLocator;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Tests that views marked with <c>[RegisterView]</c> are registered in Splat when their assembly loads.</summary>
/// <remarks>Each test holds its own resolver for its async flow, so tests running at the same time do not see each other's.</remarks>
public sealed partial class RegisterViewGeneratorTests
{
    /// <summary>The namespace of the views compiled and loaded by these tests.</summary>
    private const string LoadedNamespace = "LoadedNs";

    /// <summary>The type name of the loaded default view.</summary>
    private const string HomeViewName = "HomeView";

    /// <summary>The type name of the loaded contract view.</summary>
    private const string HomeDialogViewName = "HomeDialogView";

    /// <summary>A default view, a contract view, a singleton view and a view that does not implement the requested interface.</summary>
    private const string LoadedViewsSource = """
        using ReactiveUI;
        using ReactiveUI.Binding;
        using ReactiveUI.SourceGenerators;

        namespace LoadedNs
        {
            public sealed class HomeViewModel : ReactiveObject { }
            public sealed class OtherViewModel : ReactiveObject { }

            [RegisterView]
            public sealed class HomeView : IViewFor<HomeViewModel>
            {
                public HomeViewModel? ViewModel { get; set; }
                object? IViewFor.ViewModel { get => ViewModel; set => ViewModel = (HomeViewModel?)value; }
            }

            [RegisterView(Contract = "Dialog")]
            public sealed class HomeDialogView : IViewFor<HomeViewModel>
            {
                public HomeViewModel? ViewModel { get; set; }
                object? IViewFor.ViewModel { get => ViewModel; set => ViewModel = (HomeViewModel?)value; }
            }

            [RegisterView(Contract = "Shell", IsSingleton = true)]
            public sealed class HomeShellView : IViewFor<HomeViewModel>
            {
                public HomeViewModel? ViewModel { get; set; }
                object? IViewFor.ViewModel { get => ViewModel; set => ViewModel = (HomeViewModel?)value; }
            }

            [RegisterView<OtherViewModel>(Contract = "Mismatch")]
            public sealed class MismatchedView : IViewFor<HomeViewModel>
            {
                public HomeViewModel? ViewModel { get; set; }
                object? IViewFor.ViewModel { get => ViewModel; set => ViewModel = (HomeViewModel?)value; }
            }
        }
        """;

    /// <summary>An application that never calls the builder finds the views in Splat once the assembly has loaded.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Load_WithoutBuilder_RegistersViewsInSplat()
    {
        using var resolver = new ModernDependencyResolver();
        using var scope = resolver.WithResolver(false);

        var views = LoadViews("LoadedWithoutBuilder");

        await Assert.That(views.Get(null)?.GetType().Name).IsEqualTo(HomeViewName);
        await Assert.That(views.Get(DialogContract)?.GetType().Name).IsEqualTo(HomeDialogViewName);
        await Assert.That(views.Get(DialogContract)).IsNotSameReferenceAs(views.Get(DialogContract));
        await Assert.That(views.Get(ShellContract)?.GetType().Name).IsEqualTo("HomeShellView");
        await Assert.That(views.Get(ShellContract)).IsSameReferenceAs(views.Get(ShellContract));
        await Assert.That(views.Get("Unknown")).IsNull();
    }

    /// <summary>The view locator returns the same kind of view as before, and the same singleton as Splat.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Load_ViewLocator_SharesSingletonWithSplat()
    {
        using var resolver = new ModernDependencyResolver();
        using var scope = resolver.WithResolver(false);
        var views = LoadViews("LoadedForLocator");
        var locator = new ReactiveUI.Binding.DefaultViewLocator();
        var viewModel = views.CreateViewModel();

        await Assert.That(locator.ResolveView(viewModel, null)?.GetType().Name).IsEqualTo(HomeViewName);
        await Assert.That(locator.ResolveView(viewModel, DialogContract)?.GetType().Name).IsEqualTo(HomeDialogViewName);
        await Assert.That(locator.ResolveView(viewModel, ShellContract)).IsSameReferenceAs(views.Get(ShellContract));
    }

    /// <summary>A resolver the application sets after the assembly loaded receives the views, once each.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Load_ResolverReplacedAfterwards_RegistersViewsInTheNewResolver()
    {
        using var first = new ModernDependencyResolver();
        using var second = new ModernDependencyResolver();
        using var scope = first.WithResolver(false);
        var views = LoadViews("LoadedBeforeReplacement");
        var shell = views.Get(ShellContract);

        AppLocator.SetLocator(second);
        AppLocator.SetLocator(second);

        await Assert.That(AppLocator.Current).IsSameReferenceAs(second);
        await Assert.That(views.Get(null)?.GetType().Name).IsEqualTo(HomeViewName);
        await Assert.That(views.Get(ShellContract)).IsSameReferenceAs(shell);
        await Assert.That(second.GetServices(views.ServiceType).Count()).IsEqualTo(1);
    }

    /// <summary>An assembly that loads after the application set its resolver registers in that resolver.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Load_AfterResolverReplaced_RegistersViewsInTheCurrentResolver()
    {
        using var first = new ModernDependencyResolver();
        using var second = new ModernDependencyResolver();
        using var scope = first.WithResolver(false);
        AppLocator.SetLocator(second);

        var views = LoadViews("LoadedLate");

        await Assert.That(views.Get(null)?.GetType().Name).IsEqualTo(HomeViewName);
    }

    /// <summary>An assembly that loads while resolver notifications are suppressed still registers.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Load_NotificationsSuppressed_RegistersViews()
    {
        using var resolver = new ModernDependencyResolver();
        using var scope = resolver.WithResolver();

        var views = LoadViews("LoadedWhileSuppressed");

        await Assert.That(views.Get(null)?.GetType().Name).IsEqualTo(HomeViewName);
    }

    /// <summary>
    /// A view the application registers after the generated one stays in place when the resolver is set again or a
    /// resolver scope ends.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Load_ViewRegisteredAfterwards_WinsThroughResolverNotifications()
    {
        using var first = new ModernDependencyResolver();
        using var nested = new ModernDependencyResolver();
        using var scope = first.WithResolver(false);
        var views = LoadViews("LoadedBeforeOverride");
        var replacement = new object();
        first.Register(() => replacement, views.ServiceType);

        AppLocator.SetLocator(first);
        nested.WithResolver(false).Dispose();

        await Assert.That(views.Get(null)).IsSameReferenceAs(replacement);
        const int GeneratedAndApplicationRegistrations = 2;
        await Assert.That(first.GetServices(views.ServiceType).Count()).IsEqualTo(GeneratedAndApplicationRegistrations);
    }

    /// <summary>
    /// The views are registered when a resolver is set, so they replace a view the application put in that resolver
    /// before setting it.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Load_ViewRegisteredBeforeSettingTheResolver_IsReplacedByTheGeneratedView()
    {
        using var first = new ModernDependencyResolver();
        using var second = new ModernDependencyResolver();
        using var scope = first.WithResolver(false);
        var views = LoadViews("LoadedBeforeEarlyRegistration");
        var early = new object();
        second.Register(() => early, views.ServiceType);

        AppLocator.SetLocator(second);

        await Assert.That(views.Get(null)?.GetType().Name).IsEqualTo(HomeViewName);
    }

    /// <summary>
    /// When two assemblies register a view for the same view model and contract, the one that loads last wins in Splat
    /// and in the view locator, in the current resolver and in one set later.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Load_TwoAssembliesWithTheSameViewModel_TheLastOneWins()
    {
        using var first = new ModernDependencyResolver();
        using var second = new ModernDependencyResolver();
        using var scope = first.WithResolver(false);
        const string laterViewName = "LaterView";
        const string secondSource = """
            namespace SecondNs
            {
                [global::ReactiveUI.SourceGenerators.RegisterView]
                public sealed class LaterView : global::ReactiveUI.Binding.IViewFor<global::LoadedNs.HomeViewModel>
                {
                    public global::LoadedNs.HomeViewModel? ViewModel { get; set; }
                    object? global::ReactiveUI.Binding.IViewFor.ViewModel { get => ViewModel; set => ViewModel = (global::LoadedNs.HomeViewModel?)value; }
                }
            }
            """;
        var views = LoadViews("LoadedEarlierViews");
        _ = LoadAssembly(secondSource, "LoadedLaterViews", [MetadataReference.CreateFromFile(views.Module.Location)]);
        var locator = new ReactiveUI.Binding.DefaultViewLocator();
        var viewModel = views.CreateViewModel();

        await Assert.That(views.Get(null)?.GetType().Name).IsEqualTo(laterViewName);
        await Assert.That(locator.ResolveView(viewModel, null)?.GetType().Name).IsEqualTo(laterViewName);

        AppLocator.SetLocator(second);

        await Assert.That(views.Get(null)?.GetType().Name).IsEqualTo(laterViewName);
        await Assert.That(locator.ResolveView(viewModel, null)?.GetType().Name).IsEqualTo(laterViewName);
    }

    /// <summary>A resolver that takes no more registrations does not make loading or replacing it fail.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Load_ResolverRejectsRegistrations_DoesNotThrow()
    {
        using var first = new ModernDependencyResolver();
        var closed = new ModernDependencyResolver();
        closed.Dispose();
        using var scope = first.WithResolver(false);
        _ = LoadViews("LoadedBeforeClosedResolver");

        AppLocator.SetLocator(closed);

        await Assert.That(AppLocator.Current).IsSameReferenceAs(closed);
    }

    /// <summary>A view registered for a view model whose interface it lacks compiles and gives no Splat view.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Load_ViewWithoutTheRequestedInterface_GivesNoSplatView()
    {
        using var resolver = new ModernDependencyResolver();
        using var scope = resolver.WithResolver(false);

        var views = LoadViews("LoadedWithMismatch");

        await Assert.That(resolver.GetService(views.ServiceTypeFor("OtherViewModel"), "Mismatch")).IsNull();
    }

    /// <summary>The views of two compiled assemblies that can see each other are registered in Splat.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Load_TwoAssembliesWithInternalsVisible_RegistersBothInSplat()
    {
        var locator = new ReactiveViewLocator();
        var nested1 = new Nested1ViewModel();
        var nested2 = new Nested2ViewModel();
        using var resolver = new ModernDependencyResolver();
        using var scope = resolver.WithResolver(false);

        await Assert.That(AppLocator.Current.GetService<ReactiveViewFor1>(DialogContract)).IsTypeOf<Nested1DialogView>();
        await Assert.That(AppLocator.Current.GetService<ReactiveViewFor2>(DialogContract)).IsTypeOf<Nested2DialogView>();
        await Assert.That(AppLocator.Current.GetService<ReactiveViewFor1>(ShellContract))
            .IsSameReferenceAs(locator.ResolveView(nested1, ShellContract));
        await Assert.That(locator.ResolveView(nested2, DialogContract)).IsTypeOf<Nested2DialogView>();
    }

    /// <summary>Compiles the views with the generator, loads the assembly and runs its module initializer.</summary>
    /// <param name="assemblyName">A name no other loaded assembly has.</param>
    /// <returns>The loaded views.</returns>
    /// <exception cref="InvalidOperationException">The views do not compile.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static LoadedViews LoadViews(string assemblyName) => new(LoadAssembly(LoadedViewsSource, assemblyName, []));

    /// <summary>Compiles source with the generator, loads the assembly and runs its module initializer.</summary>
    /// <param name="source">The C# source text.</param>
    /// <param name="assemblyName">A name no other loaded assembly has.</param>
    /// <param name="references">References added to the default ones.</param>
    /// <returns>The loaded assembly.</returns>
    /// <exception cref="InvalidOperationException">The source does not compile.</exception>
    private static System.Reflection.Assembly LoadAssembly(string source, string assemblyName, MetadataReference[] references)
    {
        var (compilation, errors) = Compile(source, LanguageVersion.CSharp13, assemblyName, references);

        // The assembly is written beside the test assembly, and each run of the tests replaces it.
        var path = Path.Combine(AppContext.BaseDirectory, $"{assemblyName}.dll");
        var emitted = compilation.Emit(path);
        if (!errors.IsEmpty || !emitted.Success)
        {
            throw new InvalidOperationException(string.Join(Environment.NewLine, emitted.Diagnostics));
        }

        var assembly = System.Runtime.Loader.AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
        RuntimeHelpers.RunModuleConstructor(assembly.ManifestModule.ModuleHandle);
        return assembly;
    }

    /// <summary>The types of a loaded view assembly.</summary>
    /// <param name="Module">The loaded assembly.</param>
    private sealed record LoadedViews(System.Reflection.Assembly Module)
    {
        /// <summary>Gets <c>IViewFor&lt;HomeViewModel&gt;</c>.</summary>
        public Type ServiceType => ServiceTypeFor("HomeViewModel");

        /// <summary>Gets <c>IViewFor&lt;T&gt;</c> for one of the loaded view models.</summary>
        /// <param name="viewModelName">The view model's type name.</param>
        /// <returns>The closed interface.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Type ServiceTypeFor(string viewModelName) =>
            typeof(ReactiveUI.Binding.IViewFor<>).MakeGenericType(Module.GetType($"{LoadedNamespace}.{viewModelName}", true)!);

        /// <summary>Creates a home view model.</summary>
        /// <returns>The view model.</returns>
        public object CreateViewModel() => Activator.CreateInstance(ServiceType.GenericTypeArguments[0])!;

        /// <summary>Asks the current Splat resolver for the home view.</summary>
        /// <param name="contract">The contract, or null for none.</param>
        /// <returns>The view, or null.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public object? Get(string? contract) => AppLocator.Current.GetService(ServiceType, contract);
    }
}
