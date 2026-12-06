using Android.App;
using Android.Views;
using Android.Widget;
using ReactiveUI.SourceGenerators.Android;

namespace Mocks.WireUpControls__N__;

public static class Resource
{
    public static class Id
    {
        public const int TitleText = 1;
        public const int submit_btn = 2;
        public const int Subtitle = 3;
    }
}

[WireUpControls]
public partial class MainActivity : Activity
{
    public TextView? TitleText { get; private set; }

    [WireUpResource("submit_btn")]
    public Button? SubmitButton { get; private set; }

    [IgnoreResource]
    public TextView? IgnoredLabel { get; private set; }

    public string NonViewProperty { get; set; } = string.Empty;

    public void Init() => WireUpControls();
}

[WireUpControls(ExplicitOptIn = true)]
public partial class ProfileFragment
{
    [WireUpResource]
    public TextView? Subtitle { get; private set; }

    public Button? NotOptedIn { get; private set; }

    public void Init(View root) => WireUpControls(root);
}
