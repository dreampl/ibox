using Android.App;
using Android.Content;
using Android.Service.Notification;
using JackiVpn.Mobile.Services;

namespace JackiVpn.Mobile.Platforms.Android;

[Service(Label = "IBOX phone notification bridge", Permission = "android.permission.BIND_NOTIFICATION_LISTENER_SERVICE", Exported = true)]
[IntentFilter(["android.service.notification.NotificationListenerService"]) ]
public sealed class PhoneNotificationListener : NotificationListenerService
{
    public override void OnNotificationPosted(StatusBarNotification? notification)
    {
        var services = MobileServices.Instance;
        if (services is null || !services.Ibox.SignedIn || !services.Ibox.Phone.Share || notification?.Notification is not { } item || notification.PackageName == PackageName || (item.Flags & NotificationFlags.OngoingEvent) != 0 || (item.Flags & NotificationFlags.GroupSummary) != 0) { return; }
        var title = item.Extras?.GetCharSequence(Notification.ExtraTitle)?.ToString() ?? "Notification";
        var text = item.Extras?.GetCharSequence(Notification.ExtraText)?.ToString();
        var id = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(notification.Key + ":" + notification.PostTime)));
        services.Ibox.Phone.Add(id, notification.PackageName ?? "App", title, text);
    }
}
