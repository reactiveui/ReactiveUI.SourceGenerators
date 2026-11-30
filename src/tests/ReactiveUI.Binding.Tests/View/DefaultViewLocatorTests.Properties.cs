// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using MethodImpl = System.Runtime.CompilerServices.MethodImplAttribute;
using MethodImplOptions = System.Runtime.CompilerServices.MethodImplOptions;

namespace ReactiveUI.Binding.Tests.View;

/// <summary>Model checks for keyed view mappings and their lookup order.</summary>
public partial class DefaultViewLocatorTests
{
    /// <summary>The longest script of mapping operations.</summary>
    private const int MaxMappingOperations = 20;

    /// <summary>The number of distinct generated dispatches available for registration.</summary>
    private const int DispatchCount = 4;

    /// <summary>The contract registered in the service locator for the tiered lookup check.</summary>
    private const string ServiceContract = "shared";

    /// <summary>The marker given to a service-locator view.</summary>
    private const int ServiceMarker = -1;

    /// <summary>The marker given to a mapped view in the tiered lookup check.</summary>
    private const int MappingMarker = -2;

    /// <summary>Contracts include both spellings of the default and strings that must not be trimmed or normalized.</summary>
    private static readonly Gen<string?> Contracts = Gen.OneOf(null, string.Empty, " ", "view", "VIEW", "詳細", "é", "e\u0301");

    /// <summary>The same script run through direct and fluent mapping matches a dictionary keyed by type and normalized contract.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_MapAndUnmap_MatchTheKeyedMappings() =>
        Gen.Select(Gen.Bool, Gen.Bool, Contracts).Array[1, MaxMappingOperations].SampleAsync(static async operations =>
        {
            var direct = new DefaultViewLocator();
            var fluent = new DefaultViewLocator();
            var model = new Dictionary<(Type Type, string Contract), int>();
            var firstModel = new TestViewModel();
            var secondModel = new object();

            for (var i = 0; i < operations.Length; i++)
            {
                var (firstType, map, contract) = operations[i];
                if (firstType)
                {
                    await ApplyMappingAsync(direct, fluent, model, firstModel, contract, map ? i : null);
                }
                else
                {
                    await ApplyMappingAsync(direct, fluent, model, secondModel, contract, map ? i : null);
                }

                foreach (var locator in (DefaultViewLocator[])[direct, fluent])
                {
                    await CheckMappingAsync(locator, model, firstModel, contract);
                    await CheckMappingAsync(locator, model, secondModel, contract);
                }
            }
        });

    /// <summary>Generated lookups run newest first without reordering duplicates. A miss lets the mapping or service have its turn.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Property_ResolveView_PrefersGeneratedThenMappedThenRegistered() =>
        Gen.Select(Gen.OneOf(ServiceContract, "not-registered"), Gen.Bool, Gen.Int[0, DispatchCount - 1].Array[0, MaxMappingOperations])
            .SampleAsync(CheckLookupOrderAsync, threads: 1);

    /// <summary>Applies the same operation to both locators and keeps the dictionary in sync.</summary>
    /// <typeparam name="TModel">The mapped model type.</typeparam>
    /// <param name="direct">The locator configured directly.</param>
    /// <param name="fluent">The locator configured through a builder.</param>
    /// <param name="model">The reference mappings.</param>
    /// <param name="viewModel">The instance used for model type inference.</param>
    /// <param name="contract">The contract from the script.</param>
    /// <param name="marker">The new view's marker, or null for removal.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    private static async Task ApplyMappingAsync<TModel>(
        DefaultViewLocator direct,
        DefaultViewLocator fluent,
        Dictionary<(Type Type, string Contract), int> model,
        TModel viewModel,
        string? contract,
        int? marker)
        where TModel : class
    {
        var key = (viewModel.GetType(), contract ?? string.Empty);
        var alternate = AlternateContract(contract);
        if (marker is { } id)
        {
            model[key] = id;
            direct.Map<TModel>(() => new MarkedView<TModel>(id), contract);
            _ = fluent.CreateMappingBuilder().Map<TModel>(() => new MarkedView<TModel>(id), alternate);
        }
        else
        {
            var existed = model.Remove(key);
            await Assert.That(direct.Unmap<TModel>(contract)).IsEqualTo(existed);
            await Assert.That(fluent.Unmap<TModel>(alternate)).IsEqualTo(existed);
        }
    }

    /// <summary>Checks both instance and type-only lookups against the model.</summary>
    /// <typeparam name="TModel">The mapped model type.</typeparam>
    /// <param name="locator">The locator to check.</param>
    /// <param name="model">The reference mappings.</param>
    /// <param name="viewModel">The instance passed to the lookup.</param>
    /// <param name="contract">The contract to look up.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    private static async Task CheckMappingAsync<TModel>(
        DefaultViewLocator locator,
        Dictionary<(Type Type, string Contract), int> model,
        TModel viewModel,
        string? contract)
        where TModel : class
    {
        var normalized = contract ?? string.Empty;
        var alternate = AlternateContract(contract);
        int? expected = model.TryGetValue((typeof(TModel), normalized), out var marker) ? marker : null;
        await CheckResolvedViewAsync(locator.ResolveView(viewModel, contract), expected, viewModel);
        await CheckResolvedViewAsync(locator.ResolveView((object)viewModel, alternate), expected, viewModel);
        await CheckResolvedViewAsync<TModel>(locator.ResolveView<TModel>(alternate), expected, null);
    }

    /// <summary>Checks the view's identity and the exact model instance the lookup assigned.</summary>
    /// <typeparam name="TModel">The expected type of view model.</typeparam>
    /// <param name="resolved">The actual lookup result.</param>
    /// <param name="marker">The expected registration marker, or null if no view should resolve.</param>
    /// <param name="viewModel">The expected model, or null for a type-only lookup.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    private static async Task CheckResolvedViewAsync<TModel>(IViewFor? resolved, int? marker, TModel? viewModel)
        where TModel : class
    {
        if (marker is null)
        {
            await Assert.That(resolved).IsNull();
            return;
        }

        var view = await Assert.That(resolved).IsTypeOf<MarkedView<TModel>>();
        await Assert.That(view?.Marker).IsEqualTo(marker.Value);
        await Assert.That(view?.ViewModel).IsSameReferenceAs(viewModel);
    }

    /// <summary>Checks tier priority with the generated dispatches that claim the requested contract.</summary>
    /// <param name="contract">The requested contract.</param>
    /// <param name="map">Whether to register an explicit mapping.</param>
    /// <param name="registrations">Dispatch IDs in registration order, with possible repeats.</param>
    /// <returns>A task representing the asynchronous test operation.</returns>
    private static async Task CheckLookupOrderAsync(string contract, bool map, int[] registrations)
    {
        var locator = new DefaultViewLocator();
        var viewModel = new TestViewModel();
        var dispatches = Enumerable.Range(0, DispatchCount).Select(id => MakeDispatch(id, contract)).ToArray();

        AppLocator.CurrentMutable.Register<IViewFor<TestViewModel>>(static () => new MarkedView<TestViewModel>(ServiceMarker), ServiceContract);
        if (map)
        {
            locator.Map<TestViewModel>(static () => new MarkedView<TestViewModel>(MappingMarker), contract);
        }

        try
        {
            foreach (var id in registrations)
            {
                DefaultViewLocator.SetGeneratedViewDispatch(dispatches[id]);
            }

            var mapped = map ? MappingMarker : (int?)null;
            var registered = contract == ServiceContract ? ServiceMarker : (int?)null;
            var generated = registrations.Distinct().Where(int.IsEvenInteger).Select(static id => (int?)id).LastOrDefault();
            await CheckResolvedViewAsync(locator.ResolveView(viewModel, contract), generated ?? mapped ?? registered, viewModel);
            await CheckResolvedViewAsync(locator.ResolveView((object)viewModel, contract), generated ?? mapped, viewModel);
            await CheckResolvedViewAsync<TestViewModel>(locator.ResolveView<TestViewModel>(contract), mapped ?? registered, null);
        }
        finally
        {
            DefaultViewLocator.ResetGeneratedViewDispatchForTesting();
            AppLocator.CurrentMutable.UnregisterAll<IViewFor<TestViewModel>>(ServiceContract);
        }
    }

    /// <summary>Returns a dispatch whose even IDs claim the requested contract.</summary>
    /// <param name="id">The dispatch ID and resulting view marker.</param>
    /// <param name="contract">The contract a successful dispatch claims.</param>
    /// <returns>The reusable dispatch delegate.</returns>
    private static Func<object, string, IViewFor?> MakeDispatch(int id, string contract) =>
        (viewModel, key) => int.IsEvenInteger(id) && viewModel is TestViewModel && key == contract ? new MarkedView<TestViewModel>(id) : null;

    /// <summary>Swaps the two spellings of the default contract.</summary>
    /// <param name="contract">The original contract.</param>
    /// <returns>An equivalent contract.</returns>
    private static string? AlternateContract(string? contract)
    {
        if (contract is null)
        {
            return string.Empty;
        }

        return contract.Length == 0 ? null : contract;
    }

    /// <summary>A view marked with the mapping or lookup that supplied it.</summary>
    /// <typeparam name="TModel">The type of view model it holds.</typeparam>
    /// <param name="marker">The mapping or lookup identifier.</param>
    private sealed class MarkedView<TModel>(int marker) : IViewFor<TModel>
        where TModel : class
    {
        /// <summary>Gets the mapping or lookup identifier.</summary>
        public int Marker { get; } = marker;

        /// <inheritdoc />
        public TModel? ViewModel { get; set; }

        /// <inheritdoc />
        object? IViewFor.ViewModel
        {
            get => ViewModel;
            set => ViewModel = value as TModel;
        }
    }
}
