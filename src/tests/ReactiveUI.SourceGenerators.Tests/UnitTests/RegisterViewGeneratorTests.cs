// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using SGReactiveUI.SourceGenerators.Execute.Nested1;
using SGReactiveUI.SourceGenerators.Execute.Nested2;
using ReactiveViewLocator = ReactiveUI.Binding.Reactive.DefaultViewLocator;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Tests compile-time view registration generation for <c>[RegisterView]</c>.</summary>
public sealed partial class RegisterViewGeneratorTests
{
    /// <summary>The assembly name every single-assembly test compiles under.</summary>
    private const string AssemblyName = "RegisterViewTest";

    /// <summary>The assembly name of the library in the two-assembly tests.</summary>
    private const string LibraryAssemblyName = "Contoso.Views";

    /// <summary>The namespace of the library's view.</summary>
    private const string LibraryNamespace = "LibNs";

    /// <summary>The assembly name of the application in the two-assembly tests.</summary>
    private const string AppAssemblyName = "Contoso.App";

    /// <summary>The namespace of the application's view.</summary>
    private const string AppNamespace = "AppNs";

    /// <summary>The contract the dialog views register under.</summary>
    private const string DialogContract = "Dialog";

    /// <summary>The contract the singleton shell view registers under.</summary>
    private const string ShellContract = "Shell";

    /// <summary>Views with an inferred, a generic, a contract and a singleton registration, and an abstract view.</summary>
    private const string ViewsSource = """
        using ReactiveUI;
        using ReactiveUI.Binding;
        using ReactiveUI.SourceGenerators;

        namespace TestNs
        {
            public sealed class FirstViewModel : ReactiveObject { }
            public sealed class SecondViewModel : ReactiveObject { }

            [RegisterView]
            public sealed class FirstView : IViewFor<FirstViewModel>
            {
                public FirstViewModel? ViewModel { get; set; }
                object? IViewFor.ViewModel { get => ViewModel; set => ViewModel = (FirstViewModel?)value; }
            }

            [RegisterView(Contract = "Dialog")]
            public sealed class FirstDialogView : IViewFor<FirstViewModel>
            {
                public FirstViewModel? ViewModel { get; set; }
                object? IViewFor.ViewModel { get => ViewModel; set => ViewModel = (FirstViewModel?)value; }
            }

            [RegisterView(IsSingleton = true)]
            public sealed class SecondView : IViewFor<SecondViewModel>
            {
                public SecondViewModel? ViewModel { get; set; }
                object? IViewFor.ViewModel { get => ViewModel; set => ViewModel = (SecondViewModel?)value; }
            }

            [RegisterView(Contract = "Dialog", IsSingleton = true)]
            public sealed class SecondDialogView : IViewFor<SecondViewModel>
            {
                public SecondViewModel? ViewModel { get; set; }
                object? IViewFor.ViewModel { get => ViewModel; set => ViewModel = (SecondViewModel?)value; }
            }

            [RegisterView]
            public abstract class AbstractIgnoredView : IViewFor<FirstViewModel>
            {
                public FirstViewModel? ViewModel { get; set; }
                object? IViewFor.ViewModel { get => ViewModel; set => ViewModel = (FirstViewModel?)value; }
            }
        }
        """;

    /// <summary>Verifies that from C# 9 on .NET 5 or later a module initializer hands the views to the view locator.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Generate_ModuleInitializerSupported_RegistersDispatchOnModuleLoad()
    {
        var (generatedSource, diagnostics) = RunGenerator(ViewsSource, LanguageVersion.CSharp9);

        await Assert.That(diagnostics).IsEmpty();
        await Assert.That(generatedSource).IsNotNull();
        await Assert.That(generatedSource!).Contains("namespace ReactiveUI.SourceGenerators.Generated.RegisterViewTest");
        await Assert.That(generatedSource!).Contains("internal static class GeneratedViewRegistrations");
        await Assert.That(generatedSource!).Contains("[global::System.Runtime.CompilerServices.ModuleInitializer]");
        await Assert.That(generatedSource!).Contains("global::ReactiveUI.Binding.DefaultViewLocator.SetGeneratedViewDispatch(ResolveView);");
        await Assert.That(generatedSource!).Contains("if (instance is global::TestNs.FirstViewModel && contract.Length == 0)");
        await Assert.That(generatedSource!).Contains("if (instance is global::TestNs.FirstViewModel && contract == \"Dialog\")");
        await Assert.That(generatedSource!).Contains("private static global::TestNs.SecondView? __singletonView_");
        await Assert.That(generatedSource!).Contains("global::Splat.AppLocator.RegisterResolverCallbackChanged(RegisterServices);");
        await Assert.That(generatedSource!).Contains(
            "resolver.Register<global::ReactiveUI.Binding.IViewFor<global::TestNs.FirstViewModel>>("
            + "static () => (object)new global::TestNs.FirstDialogView() as global::ReactiveUI.Binding.IViewFor<global::TestNs.FirstViewModel>, \"Dialog\");");
        await Assert.That(generatedSource!).Contains(
            "resolver.RegisterLazySingleton<global::ReactiveUI.Binding.IViewFor<global::TestNs.SecondViewModel>>(static () => (object)GetSingletonView_");
        await Assert.That(generatedSource!).DoesNotContain("AbstractIgnoredView");
        await Assert.That(generatedSource!).DoesNotContain("IReactiveUIBuilder");
    }

    /// <summary>Verifies that below C# 9 the assembly gets a builder extension method named after it.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Generate_BelowCSharp9_EmitsBuilderMethodNamedAfterAssembly()
    {
        var (generatedSource, diagnostics) = RunGenerator(ViewsSource, LanguageVersion.CSharp8);

        await Assert.That(diagnostics).IsEmpty();
        await Assert.That(generatedSource).IsNotNull();
        await Assert.That(generatedSource!).Contains("namespace ReactiveUI.Builder");
        await Assert.That(generatedSource!).Contains("public static class GeneratedViewRegistrations_RegisterViewTest");
        await Assert.That(generatedSource!).Contains(
            "public static global::ReactiveUI.Builder.IReactiveUIBuilder RegisterGeneratedViewsFromRegisterViewTest("
            + "this global::ReactiveUI.Builder.IReactiveUIBuilder builder)");
        await Assert.That(generatedSource!).Contains("builder.RegisterView<global::TestNs.FirstView, global::TestNs.FirstViewModel>();");
        await Assert.That(generatedSource!).Contains("builder.RegisterSingletonView<global::TestNs.SecondView, global::TestNs.SecondViewModel>();");
        await Assert.That(generatedSource!).Contains(
            "builder.WithRegistration(resolver => resolver.Register<"
            + "global::ReactiveUI.Binding.IViewFor<global::TestNs.FirstViewModel>>("
            + "() => new global::TestNs.FirstDialogView(), \"Dialog\"));");
        await Assert.That(generatedSource!).Contains(
            "builder.WithRegistration(resolver => resolver.RegisterLazySingleton<"
            + "global::ReactiveUI.Binding.IViewFor<global::TestNs.SecondViewModel>>("
            + "() => new global::TestNs.SecondDialogView(), \"Dialog\"));");
        await Assert.That(generatedSource!).DoesNotContain("ModuleInitializer");
    }

    /// <summary>Verifies that a library and an application that both use the attribute register without an ambiguous call.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Generate_BuilderMethodInTwoAssemblies_AppCallsBothWithoutAmbiguity()
    {
        var (library, libraryErrors) = CreateViewAssembly(LibraryAssemblyName, LibraryNamespace, LanguageVersion.CSharp8);
        const string appSource = """
            using ReactiveUI.Builder;

            namespace AppNs
            {
                public static class Startup
                {
                    public static IReactiveUIBuilder Configure(IReactiveUIBuilder builder) =>
                        builder.RegisterGeneratedViewsFromContoso_Views().RegisterGeneratedViewsFromContoso_App();
                }
            }
            """;

        var (_, diagnostics) = RunGenerator(
            appSource + ViewSource(AppNamespace),
            LanguageVersion.CSharp8,
            AppAssemblyName,
            [library.ToMetadataReference()]);

        await Assert.That(libraryErrors).IsEmpty();
        await Assert.That(diagnostics).IsEmpty();
    }

    /// <summary>Verifies that a library and an application that both use the attribute compile together on the module-initializer path.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Generate_ModuleInitializerInTwoAssemblies_CompilesWithoutDuplicateTypes()
    {
        var (library, libraryErrors) = CreateViewAssembly(LibraryAssemblyName, LibraryNamespace, LanguageVersion.CSharp13);

        var (generatedSource, diagnostics) = RunGenerator(
            ViewSource(AppNamespace),
            LanguageVersion.CSharp13,
            AppAssemblyName,
            [library.ToMetadataReference()]);

        await Assert.That(libraryErrors).IsEmpty();
        await Assert.That(diagnostics).IsEmpty();
        await Assert.That(generatedSource!).Contains("namespace ReactiveUI.SourceGenerators.Generated.Contoso.App");
    }

    /// <summary>
    /// Verifies that two referenced assemblies that both use the attribute have their views resolved by the view
    /// locator with no registration call, each under its own contracts.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Generate_ModuleInitializerInTwoAssemblies_ViewLocatorResolvesBoth()
    {
        var nested1 = new Nested1ViewModel();
        var nested2 = new Nested2ViewModel();
        var locator = new ReactiveViewLocator();

        var shell = locator.ResolveView(nested1, ShellContract);

        await Assert.That(locator.ResolveView(nested1, DialogContract)).IsTypeOf<Nested1DialogView>();
        await Assert.That(locator.ResolveView(nested2, DialogContract)).IsTypeOf<Nested2DialogView>();
        await Assert.That(shell).IsTypeOf<Nested1ShellView>();
        await Assert.That(locator.ResolveView(nested1, ShellContract)).IsSameReferenceAs(shell);
        await Assert.That(locator.ResolveView(nested1, DialogContract)).IsNotSameReferenceAs(locator.ResolveView(nested1, DialogContract));
        await Assert.That(locator.ResolveView(nested2, ShellContract)).IsNull();
    }

    /// <summary>Verifies no source is emitted when no classes carry <c>[RegisterView]</c>.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Generate_NoViewsMarked_EmitsNothing()
    {
        const string source = """
            namespace TestNs;
            public sealed class PlainClass { }
            """;

        var (generatedSource, diagnostics) = RunGenerator(source, LanguageVersion.CSharp13);

        await Assert.That(generatedSource).IsNull();
        await Assert.That(diagnostics).IsEmpty();
    }

    /// <summary>Verifies that the module initializer is not used when the framework declares no accessible attribute.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task CanRegisterOnModuleLoad_NoAccessibleAttribute_ReturnsFalse()
    {
        var polyfill = CSharpCompilation.Create(
            "Polyfill",
            [CSharpSyntaxTree.ParseText("namespace System.Runtime.CompilerServices { internal sealed class ModuleInitializerAttribute { } }")]);

        var missing = CSharpCompilation.Create("NoReferences", options: new(OutputKind.DynamicallyLinkedLibrary));
        var inaccessible = missing.AddReferences(polyfill.ToMetadataReference());

        await Assert.That(RegisterViewGenerator.CanRegisterOnModuleLoad(missing)).IsFalse();
        await Assert.That(RegisterViewGenerator.CanRegisterOnModuleLoad(inaccessible)).IsFalse();
    }

    /// <summary>Verifies that the module initializer is used only when the view locator takes and serves generated dispatch.</summary>
    /// <param name="locatorSource">The view locator the compilation declares, or an empty string for none.</param>
    /// <param name="expected">Whether the module initializer is used.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments("", false)]
    [Arguments("public static void SetGeneratedViewDispatch() { }", false)]
    [Arguments("public static void GetRegisteredView() { }", false)]
    [Arguments("public static void SetGeneratedViewDispatch() { } public static void GetRegisteredView() { }", true)]
    public async Task CanRegisterOnModuleLoad_ViewLocatorMembers_DecideTheRoute(string locatorSource, bool expected)
    {
        var source = locatorSource.Length == 0
            ? "namespace ReactiveUI.Binding { }"
            : $"namespace ReactiveUI.Binding {{ public sealed class DefaultViewLocator {{ {locatorSource} }} }}";
        var compilation = CSharpCompilation.Create(
            "LocatorOnly",
            [CSharpSyntaxTree.ParseText(source, CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp13))],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new(OutputKind.DynamicallyLinkedLibrary));

        await Assert.That(RegisterViewGenerator.CanRegisterOnModuleLoad(compilation)).IsEqualTo(expected);
    }

    /// <summary>Verifies how an assembly name becomes the namespace and the identifier of its generated members.</summary>
    /// <param name="assemblyName">The assembly name, or null for none.</param>
    /// <param name="expectedNamespace">The expected namespace segments.</param>
    /// <param name="expectedIdentifier">The expected identifier.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments("Contoso.App", "Contoso.App", "Contoso_App")]
    [Arguments("My-App.1st..class", "My_App._1st._._class", "My_App_1st__class")]
    [Arguments(null, "Anonymous", "Anonymous")]
    public async Task GetTarget_AssemblyName_NamesGeneratedMembers(string? assemblyName, string expectedNamespace, string expectedIdentifier)
    {
        var target = RegisterViewGenerator.GetTarget(CSharpCompilation.Create(assemblyName));

        await Assert.That(target.AssemblyNamespace).IsEqualTo(expectedNamespace);
        await Assert.That(target.AssemblyIdentifier).IsEqualTo(expectedIdentifier);
    }

    /// <summary>A class that names no view model, through an interface or <c>[IViewFor&lt;T&gt;]</c>, registers nothing.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Generate_NoViewModelFound_RegistersNothing()
    {
        const string source = """
            namespace TestNs;
            [global::ReactiveUI.SourceGenerators.RegisterView]
            public sealed class OrphanView : global::System.IDisposable { public void Dispose() { } }
            """;

        var (generatedSource, errors) = RunGenerator(source, LanguageVersion.CSharp13);

        await Assert.That(generatedSource).IsNull();
        await Assert.That(errors).IsEmpty();
    }

    /// <summary>A view that gains <c>IViewFor&lt;T&gt;</c> from <c>[IViewFor&lt;T&gt;]</c> registers for that view model.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Generate_ViewModelFromIViewForAttribute_RegistersThatViewModel()
    {
        const string source = """
            namespace TestNs;
            public sealed class AttributedViewModel : global::ReactiveUI.ReactiveObject { }

            [global::ReactiveUI.SourceGenerators.IViewFor<AttributedViewModel>]
            [global::ReactiveUI.SourceGenerators.RegisterView]
            public partial class AttributedView { }
            """;

        // Only this generator runs, so the class never gains the interface and the output's errors are not checked.
        var (generatedSource, _) = RunGenerator(source, LanguageVersion.CSharp13);

        await Assert.That(generatedSource).IsNotNull();
        await Assert.That(generatedSource!).Contains("if (instance is global::TestNs.AttributedViewModel && contract.Length == 0)");
    }

    /// <summary>
    /// A view registered several times, for two view models and two contracts, gets every registration in a fixed order:
    /// by view, then view model, then contract.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Generate_OneViewRegisteredManyWays_OrdersByViewModelThenContract()
    {
        const string source = """
            namespace TestNs;
            public sealed class AViewModel : global::ReactiveUI.ReactiveObject { }
            public sealed class BViewModel : global::ReactiveUI.ReactiveObject { }

            [global::ReactiveUI.SourceGenerators.RegisterView(Contract = "Second")]
            [global::ReactiveUI.SourceGenerators.RegisterView<BViewModel>(Contract = "First")]
            [global::ReactiveUI.SourceGenerators.RegisterView]
            [global::ReactiveUI.SourceGenerators.RegisterView<BViewModel>]
            public sealed class MultiView : global::ReactiveUI.Binding.IViewFor<AViewModel>, global::ReactiveUI.Binding.IViewFor<BViewModel>
            {
                private object? _viewModel;
                AViewModel? global::ReactiveUI.Binding.IViewFor<AViewModel>.ViewModel { get => _viewModel as AViewModel; set => _viewModel = value; }
                BViewModel? global::ReactiveUI.Binding.IViewFor<BViewModel>.ViewModel { get => _viewModel as BViewModel; set => _viewModel = value; }
                object? global::ReactiveUI.Binding.IViewFor.ViewModel { get => _viewModel; set => _viewModel = value; }
            }
            """;

        var (generatedSource, errors) = RunGenerator(source, LanguageVersion.CSharp13);

        await Assert.That(errors).IsEmpty();
        await Assert.That(generatedSource).IsNotNull();
        var plainA = generatedSource!.IndexOf("instance is global::TestNs.AViewModel && contract.Length == 0", StringComparison.Ordinal);
        var secondA = generatedSource.IndexOf("instance is global::TestNs.AViewModel && contract == \"Second\"", StringComparison.Ordinal);
        var plainB = generatedSource.IndexOf("instance is global::TestNs.BViewModel && contract.Length == 0", StringComparison.Ordinal);
        var firstB = generatedSource.IndexOf("instance is global::TestNs.BViewModel && contract == \"First\"", StringComparison.Ordinal);
        await Assert.That(plainA).IsGreaterThanOrEqualTo(0);
        await Assert.That(secondA).IsGreaterThan(plainA);
        await Assert.That(plainB).IsGreaterThan(secondA);
        await Assert.That(firstB).IsGreaterThan(plainB);
    }

    /// <summary>Builds one view and view model in a namespace.</summary>
    /// <param name="namespaceName">The namespace.</param>
    /// <returns>The C# source text.</returns>
    private static string ViewSource(string namespaceName) => $$"""
        namespace {{namespaceName}}
        {
            public sealed class ShellViewModel : global::ReactiveUI.ReactiveObject { }

            [global::ReactiveUI.SourceGenerators.RegisterView]
            public sealed class ShellView : global::ReactiveUI.Binding.IViewFor<ShellViewModel>
            {
                public ShellViewModel? ViewModel { get; set; }
                object? global::ReactiveUI.Binding.IViewFor.ViewModel { get => ViewModel; set => ViewModel = (ShellViewModel?)value; }
            }
        }

        """;

    /// <summary>Compiles a library of views with the generator.</summary>
    /// <param name="assemblyName">The library's assembly name.</param>
    /// <param name="namespaceName">The namespace of its view.</param>
    /// <param name="languageVersion">The language version.</param>
    /// <returns>The compilation with the generated source, and its errors.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static (CSharpCompilation Compilation, ImmutableArray<Diagnostic> Errors) CreateViewAssembly(
        string assemblyName,
        string namespaceName,
        LanguageVersion languageVersion) =>
        Compile(ViewSource(namespaceName), languageVersion, assemblyName, []);

    /// <summary>Runs <see cref="RegisterViewGenerator"/> over one assembly named <see cref="AssemblyName"/>.</summary>
    /// <param name="source">The C# source text.</param>
    /// <param name="languageVersion">The language version.</param>
    /// <returns>The generated source text (or null) and any error diagnostics.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static (string? GeneratedSource, ImmutableArray<Diagnostic> Errors) RunGenerator(string source, LanguageVersion languageVersion) =>
        RunGenerator(source, languageVersion, AssemblyName, []);

    /// <summary>Runs <see cref="RegisterViewGenerator"/> against the given source and returns the generated file and compile errors.</summary>
    /// <param name="source">The C# source text.</param>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="assemblyName">The assembly name.</param>
    /// <param name="extraReferences">References added to the default ones.</param>
    /// <returns>The generated source text (or null) and any error diagnostics.</returns>
    private static (string? GeneratedSource, ImmutableArray<Diagnostic> Errors) RunGenerator(
        string source,
        LanguageVersion languageVersion,
        string assemblyName,
        MetadataReference[] extraReferences)
    {
        var (compilation, errors) = Compile(source, languageVersion, assemblyName, extraReferences);
        var generated = compilation.SyntaxTrees.Skip(1).FirstOrDefault()?.ToString();
        return (generated, errors);
    }

    /// <summary>Compiles source with <see cref="RegisterViewGenerator"/>.</summary>
    /// <param name="source">The C# source text.</param>
    /// <param name="languageVersion">The language version.</param>
    /// <param name="assemblyName">The assembly name.</param>
    /// <param name="extraReferences">References added to the default ones.</param>
    /// <returns>The compilation with the generated source, and its errors.</returns>
    private static (CSharpCompilation Compilation, ImmutableArray<Diagnostic> Errors) Compile(
        string source,
        LanguageVersion languageVersion,
        string assemblyName,
        MetadataReference[] extraReferences)
    {
        var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(languageVersion);
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [CSharpSyntaxTree.ParseText(source, parseOptions)],
            [.. TestCompilationReferences.CreatePortableDefault(), .. extraReferences],
            new(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new RegisterViewGenerator().AsSourceGenerator()],
            parseOptions: parseOptions);
        _ = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out _);

        var errors = outputCompilation.GetDiagnostics()
            .Where(static d => d.Severity == DiagnosticSeverity.Error)
            .ToImmutableArray();

        return ((CSharpCompilation)outputCompilation, errors);
    }
}
