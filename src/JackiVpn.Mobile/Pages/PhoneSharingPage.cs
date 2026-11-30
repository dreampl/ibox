using JackiVpn.Mobile.Services;

namespace JackiVpn.Mobile.Pages;

public sealed class PhoneSharingPage : ContentPage
{
    public PhoneSharingPage(MobileServices s)
    {
        Title = "Phone notification bridge";
        var share = new Switch { IsToggled = s.Ibox.Phone.Share };
        var text = new Switch { IsToggled = s.Ibox.Phone.IncludeText };
        var status = new Label { Text = s.Ibox.SignedIn ? "Signed in. Enable receiving on the computer too." : "Sign in with Telegram first." };
        share.Toggled += async (_, e) =>
        {
            if (e.Value && !s.Ibox.SignedIn) { share.IsToggled = false; await DisplayAlertAsync("Sign in first", "Use the same Telegram account on this phone and the computer.", "OK"); return; }
            s.Ibox.Phone.Share = e.Value;
        };
        text.Toggled += (_, e) => s.Ibox.Phone.IncludeText = e.Value;
        var permission = new Button { Text = "Open Android notification access" };
        permission.Clicked += (_, _) =>
        {
            var intent = new global::Android.Content.Intent("android.settings.ACTION_NOTIFICATION_LISTENER_SETTINGS");
            intent.AddFlags(global::Android.Content.ActivityFlags.NewTask); global::Android.App.Application.Context.StartActivity(intent);
        };
        Content = new ScrollView { Content = new VerticalStackLayout { Padding = 24, Spacing = 16, Children =
        {
            new Label { Text = "Keep your phone nearby, on your desktop", FontSize = 25 },
            new Label { Text = "Optional. App names, notification titles and battery level travel over HTTPS through your account relay to computers signed in to the same account. Summaries are held briefly in relay memory, never saved to its notification history. Android notification access is a separate permission. Keep IBOX running with network access." },
            status, new Label { Text = "Share notification summaries and battery" }, share,
            new Label { Text = "Include message text (up to 240 characters)" }, text,
            permission,
            new Label { Text = "To stop: turn sharing off here. You can also revoke IBOX notification access in Android Settings. Restarting the app does not enable sharing again after sign-out." }
        } } };
    }
}
