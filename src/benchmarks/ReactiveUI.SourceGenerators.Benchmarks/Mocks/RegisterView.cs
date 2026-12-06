using ReactiveUI.Binding.Reactive;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace Mocks.RegisterView__N__;

public sealed class LoginViewModel : ReactiveObject
{
}

public sealed class DashboardViewModel : ReactiveObject
{
}

[RegisterView]
public sealed class LoginView : IViewFor<LoginViewModel>
{
    public LoginViewModel? ViewModel { get; set; }

    object? IViewFor.ViewModel { get => ViewModel; set => ViewModel = (LoginViewModel?)value; }
}

[RegisterView(Contract = "Compact")]
public sealed class CompactLoginView : IViewFor<LoginViewModel>
{
    public LoginViewModel? ViewModel { get; set; }

    object? IViewFor.ViewModel { get => ViewModel; set => ViewModel = (LoginViewModel?)value; }
}

[RegisterView<DashboardViewModel>(IsSingleton = true)]
public sealed class DashboardView : IViewFor<DashboardViewModel>
{
    public DashboardViewModel? ViewModel { get; set; }

    object? IViewFor.ViewModel { get => ViewModel; set => ViewModel = (DashboardViewModel?)value; }
}
