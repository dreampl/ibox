using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace JackiVpn.Desktop.Services;
public static class PhoneAlertIcon
{
    public static string Name(string app) => app.ToLowerInvariant() switch
    {
        "com.apple.mobilesms" => "Messages", "com.apple.mobilemail" => "Mail", "com.apple.mobilephone" => "Phone",
        "ph.telegra.telegraph" or "org.telegram.messenger" => "Telegram", "net.whatsapp.whatsapp" or "com.whatsapp" => "WhatsApp",
        "com.burbn.instagram" => "Instagram", "com.google.gmail" => "Gmail", _ => app,
    };
    public static async System.Threading.Tasks.Task<AiAlert> FromBluetoothAsync(Domain.Bar.PhoneNotice notice,string device)
    {
        var app=Name(notice.App); ImageSource? icon=Read(null,app);
        if(icon is null)
        {
            try { var path=await ShellImages.FindAppAsync(app); if(path is not null) { icon=await ShellImages.GetAsync(path,40); } }
            catch(Exception ex) when(ex is InvalidOperationException or System.Runtime.InteropServices.COMException or IOException) { }
        }
        return new AiAlert("phone",app,notice.Title,(notice.Text is null?"":notice.Text+"\n")+"From iPhone · "+device,icon,null) { Seconds=12 };
    }
    public static ImageSource? Read(string? png, string? app = null)
    {
        if (png is { Length: <= 16384 })
        {
            try
            {
                var bytes = Convert.FromBase64String(png);
                if (bytes.Length > 8 && bytes[0] == 137 && bytes[1] == 80 && bytes[2] == 78 && bytes[3] == 71)
                {
                    using var stream = new MemoryStream(bytes); var image = new BitmapImage(); image.BeginInit(); image.CacheOption=BitmapCacheOption.OnLoad; image.DecodePixelWidth=40; image.StreamSource=stream; image.EndInit(); image.Freeze(); return image;
                }
            }
            catch (Exception ex) when (ex is FormatException or IOException or NotSupportedException or ArgumentException) { }
        }
        return app?.Contains("telegram",StringComparison.OrdinalIgnoreCase)==true ? BrandIcons.Telegram : null;
    }
}
