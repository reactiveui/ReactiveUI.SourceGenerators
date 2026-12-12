using System.ComponentModel.DataAnnotations;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace Mocks.ReactiveValidation__N__;

[ReactiveValidation]
public partial class SignUpForm
{
    public SignUpForm() => ConfigureValidation();

    [Required]
    [StringLength(50, MinimumLength = 3)]
    public ReactiveProperty<string> Name { get; } = new();

    [Required]
    [EmailAddress]
    public ReactiveProperty<string> Email { get; } = new();

    [Range(18, 120)]
    public ReactiveProperty<int> Age { get; } = new();
}
