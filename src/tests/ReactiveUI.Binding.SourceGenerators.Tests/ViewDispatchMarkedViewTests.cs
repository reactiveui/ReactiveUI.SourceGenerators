// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Reflection;
using Microsoft.CodeAnalysis.CSharp;
using ReactiveUI.Binding.SourceGenerators.Tests.Helpers;

namespace ReactiveUI.Binding.SourceGenerators.Tests;

/// <summary>Covers which view the generated dispatch answers with when views carry <c>[RegisterView]</c>.</summary>
public class ViewDispatchMarkedViewTests
{
    /// <summary>The hint name of the generated view dispatch file.</summary>
    private const string DispatchHintName = "ViewDispatch.g.cs";

    /// <summary>Marked and unmarked views that claim the same requests, and a method that says which view answers each.</summary>
    private const string Source = """
        using System;
        using ReactiveUI.Binding;
        using ReactiveUI.SourceGenerators;

        namespace ReactiveUI.SourceGenerators
        {
            [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
            internal sealed class RegisterViewAttribute : Attribute
            {
                public string Contract { get; set; }

                public bool IsSingleton { get; set; }
            }

            [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
            internal sealed class RegisterViewAttribute<T> : Attribute
            {
                public string Contract { get; set; }

                public bool IsSingleton { get; set; }
            }
        }

        namespace TestApp
        {
            public class MarkedWinsViewModel { }
            public class LastNameViewModel { }
            public class CompactViewModel { }
            public class ExcludedViewModel { }
            public class OnlyContractViewModel { }
            public class SingleViewModel { }
            public class BothContractsViewModel { }
            public class BaseViewModel { }
            public class DerivedViewModel : BaseViewModel { }

            public class ViewBase<T> : IViewFor<T>
                where T : class
            {
                public T ViewModel { get; set; }

                object IViewFor.ViewModel
                {
                    get => ViewModel;
                    set => ViewModel = (T)value;
                }
            }

            [RegisterView] public class AMarkedView : ViewBase<MarkedWinsViewModel> { }
            public class ZUnmarkedView : ViewBase<MarkedWinsViewModel> { }

            [RegisterView] public class ZLastView : ViewBase<LastNameViewModel> { }
            [RegisterView] public class AFirstView : ViewBase<LastNameViewModel> { }

            public class WideView : ViewBase<CompactViewModel> { }
            [RegisterView<CompactViewModel>(Contract = "compact")] public class NarrowView : ViewBase<CompactViewModel> { }

            [ExcludeFromViewRegistration, RegisterView] public class StillRegisteredView : ViewBase<ExcludedViewModel> { }

            [RegisterView(Contract = "only")] public class OnlyContractView : ViewBase<OnlyContractViewModel> { }

            [RegisterView(IsSingleton = true)] public class KeptView : ViewBase<SingleViewModel> { }

            [ViewContract("b"), RegisterView(Contract = "a")] public class TwoNamesView : ViewBase<BothContractsViewModel> { }

            [RegisterView] public class BaseView : ViewBase<BaseViewModel> { }
            public class DerivedView : ViewBase<DerivedViewModel> { }

            public static class Usage
            {
                public static string[] Run()
                {
                    var locator = new DefaultViewLocator();
                    var kept = locator.ResolveView(new SingleViewModel(), null);
                    return new[]
                    {
                        Name(locator.ResolveView(new MarkedWinsViewModel(), null)),
                        Name(locator.ResolveView(new LastNameViewModel(), null)),
                        Name(locator.ResolveView(new CompactViewModel(), null)),
                        Name(locator.ResolveView(new CompactViewModel(), "compact")),
                        Name(locator.ResolveView(new ExcludedViewModel(), null)),
                        Name(locator.ResolveView(new OnlyContractViewModel(), "only")),
                        Name(locator.ResolveView(new OnlyContractViewModel(), null)),
                        ReferenceEquals(kept, locator.ResolveView(new SingleViewModel(), null)).ToString(),
                        Name(locator.ResolveView(new BothContractsViewModel(), "a")),
                        Name(locator.ResolveView(new BothContractsViewModel(), "b")),
                        Name(locator.ResolveView(new BaseViewModel(), null)),
                        Name(locator.ResolveView(new DerivedViewModel(), null)),
                    };
                }

                private static string Name(object view) => view == null ? "none" : view.GetType().Name;
            }
        }
        """;

    /// <summary>
    /// A marked view beats an unmarked one, the marked view whose name sorts last beats other marked views, and the
    /// contracts and single instance <c>[RegisterView]</c> names are used.
    /// </summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task MarkedViews_AnswerAsSourceGeneratorsRegistersThem()
    {
        var result = TestHelper.RunGenerator(Source, LanguageVersion.CSharp11);
        await result.CompilationSucceeds();

        var (assembly, context) = TestHelper.EmitAndLoad(result, true);
        try
        {
            var run = assembly.GetType("TestApp.Usage")!.GetMethod("Run", BindingFlags.Public | BindingFlags.Static)!;
            await Assert.That((string[])run.Invoke(null, null)!).IsEquivalentTo(
                [
                    "AMarkedView",
                    "ZLastView",
                    "WideView",
                    "NarrowView",
                    "StillRegisteredView",
                    "OnlyContractView",
                    "OnlyContractView",
                    "True",
                    "TwoNamesView",
                    "TwoNamesView",
                    "BaseView",
                    "DerivedView",
                ],
                TUnit.Assertions.Enums.CollectionOrdering.Matching);
        }
        finally
        {
            context.Unload();
        }
    }

    /// <summary>Each registration is recorded in assembly metadata, which a referencing project's analyzer reads.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Registrations_AreRecordedInAssemblyMetadata()
    {
        var result = TestHelper.RunGenerator(Source, LanguageVersion.CSharp11);

        await result.GeneratedSourceContains(
            DispatchHintName,
            "AssemblyMetadataAttribute(\"ReactiveUI.Binding.View\", \"global::TestApp.CompactViewModel|global::TestApp.NarrowView|compact\")");
        await result.GeneratedSourceContains(
            DispatchHintName,
            "AssemblyMetadataAttribute(\"ReactiveUI.Binding.View\", \"global::TestApp.ExcludedViewModel|global::TestApp.StillRegisteredView|\")");
    }

    /// <summary>A marked view keeps what <c>[SingleInstanceView]</c> and <c>[IViewFor]</c> say about it.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task MarkedView_KeepsItsSingleInstanceAndItsAttributeViewModel()
    {
        const string AttributeSource = """

            namespace ReactiveUI.SourceGenerators
            {
                [AttributeUsage(AttributeTargets.Class)]
                internal sealed class IViewForAttribute<T> : Attribute { }
            }

            namespace TestApp
            {
                public class OnceViewModel { }
                public class AttributeViewModel { }

                [SingleInstanceView, RegisterView] public class OnceView : ViewBase<OnceViewModel> { }
                [IViewFor<AttributeViewModel>, RegisterView] public partial class AttributeView { }
            }
            """;
        var result = TestHelper.RunGenerator(Source + AttributeSource, LanguageVersion.CSharp11);

        await result.CompilationSucceeds();
        await result.GeneratedSourceContains(DispatchHintName, "private static global::TestApp.OnceView ");
        await result.GeneratedSourceContains(DispatchHintName, "global::TestApp.AttributeViewModel|global::TestApp.AttributeView|");
    }

    /// <summary>A view whose <c>[RegisterView]</c> names another view model is recorded only for the one it names.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task RegistrationForAnotherViewModel_IsRecordedOnlyForThatViewModel()
    {
        const string OtherViewModelSource = """

            namespace TestApp
            {
                public class DeclaredViewModel { }
                public class NamedViewModel { }

                [RegisterView<NamedViewModel>(Contract = "named")] public class NamingView : ViewBase<DeclaredViewModel> { }
            }
            """;
        var result = TestHelper.RunGenerator(Source + OtherViewModelSource, LanguageVersion.CSharp11);

        await result.CompilationSucceeds();
        await result.GeneratedSourceContains(DispatchHintName, "global::TestApp.NamedViewModel|global::TestApp.NamingView|named");
        await result.GeneratedSourceDoesNotContain(DispatchHintName, "global::TestApp.DeclaredViewModel|global::TestApp.NamingView|");
    }
}
