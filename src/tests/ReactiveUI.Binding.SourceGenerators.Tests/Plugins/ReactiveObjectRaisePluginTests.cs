// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using ReactiveUI.Binding.SourceGenerators.Plugins.PropertyRaise;

namespace ReactiveUI.Binding.SourceGenerators.Tests.Plugins;

/// <summary>
/// Tests how <see cref="ReactiveObjectRaisePlugin"/> finds ReactiveUI's raise extensions. The tests declare stand-ins
/// for ReactiveUI's types in source, so each one controls exactly which types and members exist.
/// </summary>
public class ReactiveObjectRaisePluginTests
{
    /// <summary>The <c>IReactiveObject</c> stand-in.</summary>
    private const string ReactiveObjectInterface = "namespace ReactiveUI { public interface IReactiveObject { } }\n";

    /// <summary>Extensions in the lean flavour's namespace, with both raise methods.</summary>
    private const string LeanExtensions = """
        namespace ReactiveUI
        {
            public static class IReactiveObjectExtensions
            {
                public static void RaisePropertyChanged(IReactiveObject o, string n) { }
                public static void RaisePropertyChanging(IReactiveObject o, string n) { }
            }
        }

        """;

    /// <summary>A view model that implements the interface by hand.</summary>
    private const string HandWrittenViewModel = "namespace Consumer { public class Vm : global::ReactiveUI.IReactiveObject { } }\n";

    /// <summary>The lean extensions' fully qualified name.</summary>
    private const string LeanExtensionsName = "global::ReactiveUI.IReactiveObjectExtensions";

    /// <summary>The view model every test asks about.</summary>
    private const string ViewModelName = "Consumer.Vm";

    /// <summary>The plugins are declared strongest first, so the first that applies wins.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Affinity_OutranksTheOtherRaisePlugins()
    {
        var reactive = new ReactiveObjectRaisePlugin().Affinity;

        await Assert.That(reactive).IsGreaterThan(new RaiseMethodRaisePlugin().Affinity);
        await Assert.That(new RaiseMethodRaisePlugin().Affinity).IsGreaterThan(new PartialTypeRaisePlugin().Affinity);
    }

    /// <summary>A compilation without ReactiveUI has nothing to raise through.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Select_NoReactiveUI_ReturnsNull()
    {
        var (type, compilation) = Load("namespace Consumer { public class Vm { } }");

        await Assert.That(new ReactiveObjectRaisePlugin().Select(type, compilation)).IsNull();
    }

    /// <summary>A type that does not implement <c>IReactiveObject</c> is not raised this way.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Select_NotAReactiveObject_ReturnsNull()
    {
        const string source = $"{ReactiveObjectInterface}{LeanExtensions}namespace Consumer {{ public class Vm {{ }} }}";
        var (type, compilation) = Load(source);

        await Assert.That(new ReactiveObjectRaisePlugin().Select(type, compilation)).IsNull();
    }

    /// <summary>The interface itself raises through the extensions the compilation references.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Select_TheInterfaceItself_UsesTheCompilationsExtensions()
    {
        const string source = $"{ReactiveObjectInterface}{LeanExtensions}";
        var compilation = Compile(source);
        var type = compilation.GetTypeByMetadataName("ReactiveUI.IReactiveObject")!;

        var raise = new ReactiveObjectRaisePlugin().Select(type, compilation);

        await Assert.That(raise).IsNotNull();
        await Assert.That(raise!.Changed.Owner).IsEqualTo(LeanExtensionsName);
    }

    /// <summary>
    /// A hand-written <c>IReactiveObject</c> has no ReactiveUI base, so it takes the extensions of whichever flavour the
    /// compilation references, here the System.Reactive one.
    /// </summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Select_HandWrittenReactiveObject_UsesTheReactiveFlavour()
    {
        const string reactiveExtensions = """
            namespace ReactiveUI.Reactive
            {
                public static class IReactiveObjectExtensions
                {
                    public static void RaisePropertyChanged(global::ReactiveUI.IReactiveObject o, string n) { }
                    public static void RaisePropertyChanging(global::ReactiveUI.IReactiveObject o, string n) { }
                }
            }

            """;
        const string source = $"{ReactiveObjectInterface}{reactiveExtensions}{HandWrittenViewModel}";
        var (type, compilation) = Load(source);

        var raise = new ReactiveObjectRaisePlugin().Select(type, compilation);

        await Assert.That(raise).IsNotNull();
        await Assert.That(raise!.Changing!.Value.Owner).IsEqualTo("global::ReactiveUI.Reactive.IReactiveObjectExtensions");
    }

    /// <summary>A base type that does not bind is skipped, and the compilation's extensions are used.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Select_UnresolvedBaseType_UsesTheCompilationsExtensions()
    {
        const string source = $"{ReactiveObjectInterface}{LeanExtensions}namespace Consumer {{ public class Vm : Missing, global::ReactiveUI.IReactiveObject {{ }} }}";
        var (type, compilation) = Load(source);

        var raise = new ReactiveObjectRaisePlugin().Select(type, compilation);

        await Assert.That(raise).IsNotNull();
        await Assert.That(raise!.Changed.Owner).IsEqualTo(LeanExtensionsName);
    }

    /// <summary>Without an extension class there is nothing to call.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Select_NoExtensionClass_ReturnsNull()
    {
        const string source = $"{ReactiveObjectInterface}{HandWrittenViewModel}";
        var (type, compilation) = Load(source);

        await Assert.That(new ReactiveObjectRaisePlugin().Select(type, compilation)).IsNull();
    }

    /// <summary>A member named like the raise method that is not a method cannot be called.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Select_RaiseChangedIsAProperty_ReturnsNull()
    {
        const string extensions = """
            namespace ReactiveUI
            {
                public static class IReactiveObjectExtensions
                {
                    public static int RaisePropertyChanged => 0;
                    public static void RaisePropertyChanging(IReactiveObject o, string n) { }
                }
            }

            """;
        const string source = $"{ReactiveObjectInterface}{extensions}{HandWrittenViewModel}";
        var (type, compilation) = Load(source);

        await Assert.That(new ReactiveObjectRaisePlugin().Select(type, compilation)).IsNull();
    }

    /// <summary>An instance method, or a static method the consumer cannot reach, cannot be called as an extension.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Select_RaiseChangingNotCallable_ReturnsNull()
    {
        const string extensions = """
            namespace ReactiveUI
            {
                public class IReactiveObjectExtensions
                {
                    public static void RaisePropertyChanged(IReactiveObject o, string n) { }
                    public void RaisePropertyChanging(IReactiveObject o, string n) { }
                    private static void RaisePropertyChanging(IReactiveObject o, int n) { }
                }
            }

            """;
        const string source = $"{ReactiveObjectInterface}{extensions}{HandWrittenViewModel}";
        var (type, compilation) = Load(source);

        await Assert.That(new ReactiveObjectRaisePlugin().Select(type, compilation)).IsNull();
    }

    /// <summary>Compiles the source and finds the view model.</summary>
    /// <param name="source">The source declaring <see cref="ViewModelName"/>.</param>
    /// <returns>The view model and its compilation.</returns>
    private static (INamedTypeSymbol Type, Compilation Compilation) Load(string source)
    {
        var compilation = Compile(source);
        return (compilation.GetTypeByMetadataName(ViewModelName)!, compilation);
    }

    /// <summary>Compiles the source against the core library alone, so only the stand-ins declare ReactiveUI's types.</summary>
    /// <param name="source">The source.</param>
    /// <returns>The compilation.</returns>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static CSharpCompilation Compile(string source) =>
        CSharpCompilation.Create(
            "RaisePluginTest",
            [CSharpSyntaxTree.ParseText(source)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new(OutputKind.DynamicallyLinkedLibrary));
}
