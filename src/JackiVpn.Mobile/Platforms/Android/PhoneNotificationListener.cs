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
        string? appName = null, iconPng = null;
        try
        {
            if (notification.PackageName is { } package && PackageManager is { } manager)
            {
                var info = manager.GetApplicationInfo(package, 0);
                appName = info is null ? package : manager.GetApplicationLabel(info);
                var drawable = manager.GetApplicationIcon(package);
                if (drawable is not null)
                {
                    using var bitmap = global::Android.Graphics.Bitmap.CreateBitmap(40,40,global::Android.Graphics.Bitmap.Config.Argb8888!);
                    using var canvas = new global::Android.Graphics.Canvas(bitmap!); drawable.SetBounds(0,0,40,40); drawable.Draw(canvas);
                    using var png = new MemoryStream(); bitmap!.Compress(global::Android.Graphics.Bitmap.CompressFormat.Png!,100,png);
                    if (png.Length <= 12288) { iconPng = Convert.ToBase64String(png.ToArray()); }
                }
            }
        }
        catch (Exception ex) when (ex is global::Android.Content.PM.PackageManager.NameNotFoundException or Java.Lang.SecurityException) { }
        services.Ibox.Phone.Add(id, notification.PackageName ?? "App", title, text, appName, iconPng);
    }
}
