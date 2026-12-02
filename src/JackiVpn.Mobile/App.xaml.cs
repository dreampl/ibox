using JackiVpn.Mobile.Localization;
using JackiVpn.Mobile.Services;

namespace JackiVpn.Mobile;

public partial class App : Microsoft.Maui.Controls.Application
{
    private readonly IServiceProvider _services;

    public App(IServiceProvider services, MobileServices app)
    {
        InitializeComponent();
        UserAppTheme = AppTheme.Dark;
        _services = services;
        L.Instance.Apply("auto");
        app.Settings.Changed += (_,s) => MainThread.BeginInvokeOnMainThread(() => { Controls.Motion.Configure(s.Ui); if (_theme != s.Ui.Theme) { _theme=s.Ui.Theme; Appearance.Apply(_theme.Value); } });
        RequestedThemeChanged += (_,_) => { if (app.Settings.Current.Ui.Theme==Domain.Settings.AppTheme.System) { Appearance.Apply(Domain.Settings.AppTheme.System); } };
        _ = StartAsync(app);
    }

    private Domain.Settings.AppTheme? _theme;

    private async Task StartAsync(MobileServices app)
    {
        await app.InitializeAsync();
        _ = app.Privacy.StartAsync(CancellationToken.None);
        MainThread.BeginInvokeOnMainThread(() => { Controls.Motion.Configure(app.Settings.Current.Ui); _theme=app.Settings.Current.Ui.Theme;Appearance.Apply(_theme.Value); L.Instance.Apply(app.Settings.Current.Ui.Language); });
    }

    /// <summary>A new Shell for every window: Android creates a new activity (and window) after Back + reopen.</summary>
    protected override Window CreateWindow(IActivationState? activationState) =>
        new(_services.GetRequiredService<AppShell>()) { Title = "IBOX" };
}
