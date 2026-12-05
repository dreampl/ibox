using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Microsoft.Extensions.Logging;

namespace JackiVpn.Mobile;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ScreenOrientation = ScreenOrientation.Portrait,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
// Long-pressing the quick-settings tile opens the app.
[IntentFilter(["android.service.quicksettings.action.QS_TILE_PREFERENCES"])]
[IntentFilter([Intent.ActionView],Categories=[Intent.CategoryDefault,Intent.CategoryBrowsable],DataScheme=JackiVpn.Application.Account.LoginReturn.Scheme,DataHost=JackiVpn.Application.Account.LoginReturn.Host)]
public class MainActivity : MauiAppCompatActivity
{
    private Android.Views.View? _statusBackdrop;
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        Window?.SetSoftInputMode(Android.Views.SoftInput.AdjustResize);
        Services.Appearance.Changed+=OnAppearanceChanged;
        ApplyBars();

        OpenRoute(Intent);
    }

    private void OnAppearanceChanged(object? sender,EventArgs e)=>MainThread.BeginInvokeOnMainThread(ApplyBars);
    internal void ApplyBars()
    {
        if(Window is null) { return; }
        var light=Microsoft.Maui.Controls.Application.Current?.RequestedTheme==AppTheme.Light;
        var background=Android.Graphics.Color.ParseColor(light?"#F2F5FA":"#11151C");
        Window.SetBackgroundDrawable(new Android.Graphics.Drawables.ColorDrawable(background));
        if(OperatingSystem.IsAndroidVersionAtLeast(35) && Window.DecorView is Android.Widget.FrameLayout decor)
        {
            // Android 15 draws the status bar transparently over the app window.
            var height=AndroidX.Core.View.ViewCompat.GetRootWindowInsets(decor)?.GetInsets(AndroidX.Core.View.WindowInsetsCompat.Type.StatusBars())?.Top??0;
            if(_statusBackdrop is null)
            {
                _statusBackdrop=new Android.Views.View(this) {Clickable=false,Focusable=false,ImportantForAccessibility=Android.Views.ImportantForAccessibility.No};
                decor.AddView(_statusBackdrop);
            }
            _statusBackdrop.LayoutParameters=new Android.Widget.FrameLayout.LayoutParams(Android.Views.ViewGroup.LayoutParams.MatchParent,height) {Gravity=Android.Views.GravityFlags.Top};
            _statusBackdrop.SetBackgroundColor(background);_statusBackdrop.BringToFront();
        }
        if(!OperatingSystem.IsAndroidVersionAtLeast(35))
        {
            var color=Android.Graphics.Color.ParseColor(light?"#F2F5FA":"#11151C");
            Window.SetStatusBarColor(color);Window.SetNavigationBarColor(color);Window.StatusBarContrastEnforced=false;
        }
        Window.NavigationBarContrastEnforced=false;
        var controller=AndroidX.Core.View.WindowCompat.GetInsetsController(Window,Window.DecorView);
        if(controller is not null) { controller.AppearanceLightStatusBars=light;controller.AppearanceLightNavigationBars=light; }
    }
    protected override void OnDestroy()
    {
        if(_statusBackdrop?.Parent is Android.Views.ViewGroup parent)parent.RemoveView(_statusBackdrop);
        _statusBackdrop?.Dispose();_statusBackdrop=null;
        Services.Appearance.Changed-=OnAppearanceChanged; base.OnDestroy();
    }
    public override void OnConfigurationChanged(Android.Content.Res.Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);Window?.DecorView.Post(ApplyBars);
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        OpenRoute(intent);
    }

    /// <summary>The widget's server button opens the Servers tab.</summary>
    private static void OpenRoute(Intent? intent)
    {
        if(JackiVpn.Application.Account.LoginReturn.IsCallback(intent?.DataString)) {intent!.SetData(null);return;}
        if (intent?.GetStringExtra(Platforms.Android.QuickToggle.RouteExtra) is not "servers")
        {
            return;
        }

        intent.RemoveExtra(Platforms.Android.QuickToggle.RouteExtra);
        _ = Task.Run(async () =>
        {
            for (var i = 0; i < 40 && Shell.Current is null; i++)
            {
                await Task.Delay(100);
            }

            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                try
                {
                    if (Shell.Current is { } shell)
                    {
                        await shell.GoToAsync("//servers");
                    }
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    Services.MobileServices.Instance?.Logger.LogDebug("Open route failed: {Error}", ex.Message);
                }
            });
        });
    }

    protected override void OnResume()
    {
        base.OnResume();
        ApplyBars();
        Services.MobileServices.Instance?.SetForeground(true);
        Sync()?.SetForeground(true);
    }

    protected override void OnPause()
    {
        Services.MobileServices.Instance?.SetForeground(false);
        Sync()?.SetForeground(false);
        base.OnPause();
    }

    /// <summary>"Sync device" answers scans from the user's other devices only while the app is on screen.</summary>
    private static ViewModels.EcosystemViewModel? Sync()
    {
        try
        {
            return IPlatformApplication.Current?.Services.GetService(typeof(ViewModels.EcosystemViewModel)) as ViewModels.EcosystemViewModel;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException)
        {
            return null;
        }
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        Platforms.Android.VpnPermission.OnResult(requestCode, resultCode);
    }
}
