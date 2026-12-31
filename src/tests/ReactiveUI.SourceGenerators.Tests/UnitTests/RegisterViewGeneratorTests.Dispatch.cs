// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Splat;

namespace ReactiveUI.SourceGenerator.Tests;

/// <summary>Tests which view the view locator gets from the generated dispatch.</summary>
public sealed partial class RegisterViewGeneratorTests
{
    /// <summary>Marked views, and the views without <c>[RegisterView]</c> that derive from their view models.</summary>
    private const string DispatchViewsSource = """
        using ReactiveUI;
        using ReactiveUI.Binding;
        using ReactiveUI.SourceGenerators;

        namespace LoadedNs
        {
            public class BaseViewModel : ReactiveObject { }
            public class DerivedViewModel : BaseViewModel { }
            public class ContractDerivedViewModel : BaseViewModel { }
            public class KeptDerivedViewModel : BaseViewModel { }
            public class ExcludedDerivedViewModel : BaseViewModel { }
            public class UnbuildableDerivedViewModel : BaseViewModel { }
            public class AttributeDerivedViewModel : BaseViewModel { }
            public class SharedViewModel : ReactiveObject { }
            public interface IPage { }
            public class PageViewModel : ReactiveObject, IPage { }
            public class MarkedDerivedViewModel : PlainBaseViewModel { }
            public class PlainBaseViewModel : ReactiveObject { }

            public class ViewBase<T> : IViewFor<T>
                where T : class
            {
                public T? ViewModel { get; set; }

                object? IViewFor.ViewModel
                {
                    get => ViewModel;
                    set => ViewModel = (T?)value;
                }
            }

            [RegisterView] public sealed class ABaseView : ViewBase<BaseViewModel> { }
            public sealed class DerivedView : ViewBase<DerivedViewModel> { }
            [ViewContract("wide")] public sealed class ContractDerivedView : ViewBase<ContractDerivedViewModel> { }
            [SingleInstanceView] public sealed class KeptDerivedView : ViewBase<KeptDerivedViewModel> { }
            [ExcludeFromViewRegistration] public sealed class ExcludedDerivedView : ViewBase<ExcludedDerivedViewModel> { }
            public sealed class UnbuildableDerivedView : ViewBase<UnbuildableDerivedViewModel> { public UnbuildableDerivedView(int size) { } }
            [IViewFor<AttributeDerivedViewModel>] public partial class AttributeDerivedView : IViewFor { public object? ViewModel { get; set; } }

            [RegisterView] public sealed class ZFirstSharedView : ViewBase<SharedViewModel> { }
            [RegisterView] public sealed class ASharedView : ViewBase<SharedViewModel> { }

            [RegisterView] public sealed class APageView : ViewBase<IPage> { }
            public sealed class PageView : ViewBase<PageViewModel> { }

            public sealed class APlainBaseView : ViewBase<PlainBaseViewModel> { }
            [RegisterView] public sealed class ZMarkedDerivedView : ViewBase<MarkedDerivedViewModel> { }
        }
        """;

    /// <summary>The dispatch views, compiled and loaded once.</summary>
    private static readonly Lazy<System.Reflection.Assembly> DispatchViews =
        new(static () => LoadAssembly(DispatchViewsSource, "LoadedDispatchViews", []));

    /// <summary>A derived view model gets its own view, though only its base's view is marked.</summary>
    /// <param name="viewModel">The view model's type name.</param>
    /// <param name="contract">The contract asked for.</param>
    /// <param name="view">The view expected.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments("BaseViewModel", null, "ABaseView")]
    [Arguments("DerivedViewModel", null, "DerivedView")]
    [Arguments("ContractDerivedViewModel", null, "ABaseView")]
    [Arguments("KeptDerivedViewModel", null, "KeptDerivedView")]
    [Arguments("ExcludedDerivedViewModel", null, "ABaseView")]
    [Arguments("UnbuildableDerivedViewModel", null, "ABaseView")]
    [Arguments("AttributeDerivedViewModel", null, "AttributeDerivedView")]
    [Arguments("SharedViewModel", null, "ZFirstSharedView")]
    [Arguments("PageViewModel", null, "PageView")]
    [Arguments("MarkedDerivedViewModel", null, "ZMarkedDerivedView")]
    public async Task Dispatch_AnswersWithTheMostSpecificView(string viewModel, string? contract, string view)
    {
        using var resolver = new ModernDependencyResolver();
        using var scope = resolver.WithResolver(false);
        var instance = Activator.CreateInstance(DispatchViews.Value.GetType($"{LoadedNamespace}.{viewModel}", true)!)!;

        var resolved = new ReactiveUI.Binding.DefaultViewLocator().ResolveView(instance, contract);

        await Assert.That(resolved?.GetType().Name).IsEqualTo(view);
    }
}
