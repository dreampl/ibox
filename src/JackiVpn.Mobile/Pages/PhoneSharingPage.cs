using JackiVpn.Mobile.Controls;
using JackiVpn.Mobile.Localization;
using JackiVpn.Mobile.Services;

namespace JackiVpn.Mobile.Pages;

public sealed class PhoneSharingPage : AnimatedPage
{
    private static string Tx(string en,string fa)=>L.IsPersian?fa:en;
    public PhoneSharingPage(MobileServices s)
    {
        Title=Tx("Phone bridge","اتصال گوشی");Shell.SetNavBarIsVisible(this,true);
        var share=new ToggleSwitch {IsToggled=s.Ibox.Phone.Share};
        var text=new ToggleSwitch {IsToggled=s.Ibox.Phone.IncludeText};
        var status=new Label {Text=s.Ibox.SignedIn?Tx("Use the same account on your computer.","در کامپیوتر هم با همین حساب وارد شو."):Tx("Sign in with Telegram first.","ابتدا با تلگرام وارد شو."),Style=(Style)Microsoft.Maui.Controls.Application.Current!.Resources["Caption"]};
        share.PropertyChanged+=async(_,e)=>
        {
            if(e.PropertyName!=nameof(ToggleSwitch.IsToggled)) {return;}
            if(share.IsToggled && !s.Ibox.SignedIn)
            {
                share.IsToggled=false;
                await DisplayAlertAsync(Tx("Sign in first","ابتدا وارد شو"),Tx("Use the same Telegram account on both devices.","روی هر دو دستگاه از یک حساب تلگرام استفاده کن."),L.Get("Ok"));return;
            }
            s.Ibox.Phone.Share=share.IsToggled;
        };
        text.PropertyChanged+=(_,e)=> {if(e.PropertyName==nameof(ToggleSwitch.IsToggled)) {s.Ibox.Phone.IncludeText=text.IsToggled;}};
        var notifications=new SettingGroup {Header=Tx("Optional sharing","اشتراک‌گذاری اختیاری")};
        notifications.Rows.Add(new SettingRow {Icon="devices",Tint=Rtl.Res("Primary2"),Title=Tx("Notifications & battery","اعلان‌ها و باتری"),Subtitle=Tx("Show summaries in desktop IBAR.","نمایش خلاصه‌ها در IBAR دسکتاپ"),Trailing=share});
        notifications.Rows.Add(new SettingRow {Icon="file",Tint=Rtl.Res("Upload"),Title=Tx("Include message text","نمایش متن پیام"),Subtitle=Tx("Up to 240 characters","حداکثر ۲۴۰ نویسه"),Trailing=text});
        var permission=new Button {Text=Tx("Android notification access","مجوز دسترسی به اعلان‌های اندروید"),Style=(Style)Microsoft.Maui.Controls.Application.Current!.Resources["Primary"]};
        permission.Clicked+=(_,_)=> {var intent=new global::Android.Content.Intent("android.settings.ACTION_NOTIFICATION_LISTENER_SETTINGS");intent.AddFlags(global::Android.Content.ActivityFlags.NewTask);global::Android.App.Application.Context.StartActivity(intent);};
        Content=new ScrollView {Content=new VerticalStackLayout {Padding=22,Spacing=18,Children=
        {
            new Icon {Name="phone",Size=46,WidthRequest=52,HeightRequest=52,Color=Rtl.Res("Primary2"),HorizontalOptions=LayoutOptions.Center,Margin=new Thickness(0,18)},
            new Label {Text=Tx("Your phone, on your desktop","گوشی‌ات، کنار دسکتاپ"),FontSize=25,FontFamily="OpenSansSemibold",HorizontalTextAlignment=TextAlignment.Center},
            status,notifications,permission,
            new Label {Text=Tx("Optional. Notification summaries and battery are sent through your account relay over HTTPS. Keep IBOX running. Turn sharing off here or revoke notification access in Android Settings to stop.","اختیاری است. خلاصهٔ اعلان‌ها و باتری از مسیر رلهٔ حساب با HTTPS ارسال می‌شوند. IBOX را فعال نگه دار. برای توقف، اشتراک‌گذاری را اینجا خاموش کن یا مجوز اعلان را از تنظیمات اندروید بردار."),Style=(Style)Microsoft.Maui.Controls.Application.Current!.Resources["Hint"]}
        }}};
    }
}
