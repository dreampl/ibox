using System.Globalization;
using System.Text.Json.Nodes;
using JackiVpn.Application.Account;
using JackiVpn.Mobile.Services;
using JackiVpn.Mobile.Controls;
using JackiVpn.Mobile.Localization;

namespace JackiVpn.Mobile.Pages;

public sealed class AccountManagementPage : ContentPage
{
    private readonly MobileServices _services;
    private readonly VerticalStackLayout _body = new() { Spacing = 12 };
    private readonly Label _status = new() { LineBreakMode = LineBreakMode.WordWrap };
    private bool _family;
    private bool _appeared;
    private View? _permissionCard;
    private Label? _privacy;
    private AccountControl? _control;
    private readonly ToggleSwitch _allow = new();
    public AccountManagementPage(MobileServices services)
    {
        _services = services;
        Title = L.IsPersian?"دستگاه‌ها و خانواده":"Devices & Nex Family";
        FlowDirection=L.Flow;Shell.SetNavBarIsVisible(this,true);
        var allow = _allow;
        allow.IsToggled = services.Ibox.Control?.AllowRemote == true;
        allow.PropertyChanged += (_, e) => { if(e.PropertyName==nameof(ToggleSwitch.IsToggled) && services.Ibox.Control is { } control) control.AllowRemote=allow.IsToggled; };
        var root = new VerticalStackLayout { Padding = new Thickness(20,12,20,32), Spacing = 16 };
        root.Add(new PageHeading {Title=Tx("Account control","کنترل حساب"),Subtitle=Tx("Your devices, connection access and Nex Family","دستگاه‌ها، دسترسی اتصال و خانوادهٔ Nex")});
        var categories=new SegmentedControl {Items=L.IsPersian?new[]{"دستگاه‌ها","خانوادهٔ Nex"}:new[]{"Devices","Nex Family"}};
        categories.PropertyChanged+=async(_,e)=> {if(e.PropertyName==nameof(SegmentedControl.SelectedIndex)) {_family=categories.SelectedIndex==1;if(_permissionCard is not null)_permissionCard.IsVisible=!_family;if(_privacy is not null)_privacy.IsVisible=!_family;await Refresh();}};
        root.Add(categories);
        var permission=new Grid {ColumnDefinitions={new(GridLength.Star),new(GridLength.Auto)},ColumnSpacing=12};
        permission.Add(new VerticalStackLayout {Spacing=4,Children={Text(Tx("Allow remote connection control","اجازهٔ کنترل از راه دور"),true),Text(Tx("Other devices on your account can connect or disconnect this device. Turn this off to keep control here.","دستگاه‌های دیگر حسابت می‌توانند اتصال این دستگاه را روشن یا خاموش کنند. با خاموش‌کردنش، کنترل فقط روی همین دستگاه می‌ماند."))}});
        permission.Add(allow,1);
        _permissionCard=Section("shield",Tx("Access on this device","دسترسی این دستگاه"),Tx("Only devices signed into your account","فقط دستگاه‌های واردشده به حساب خودت"),permission);root.Add(_permissionCard);
        var toolbar=new Grid {ColumnDefinitions={new(GridLength.Star),new(GridLength.Auto)},ColumnSpacing=8};
        _privacy=Text(Tx("Connection details sync; config secrets stay on each device.","وضعیت اتصال همگام می‌شود؛ رمز کانفیگ روی دستگاه می‌ماند."));toolbar.Add(_privacy);
        toolbar.Add(Action("Refresh",Refresh),1);root.Add(toolbar);
        _status.SetDynamicResource(Label.StyleProperty,"Caption");root.Add(_status);root.Add(_body);
        root.Add(Section("phone",Tx("Phone notifications","اعلان‌های گوشی"),Tx("Optional link to IBAR on your computer","پل اختیاری به IBAR روی کامپیوتر"),Action("Phone notification bridge",async()=>await Navigation.PushAsync(new PhoneSharingPage(_services)))));
        Content = new ScrollView { Content = root };
    }
    private static string Tx(string en,string fa)=>L.IsPersian?fa:en;
    internal static Border Section(string icon,string title,string detail,View body)
    {
        var mark=new Icon {Name=icon,Size=24};mark.SetDynamicResource(Icon.ColorProperty,"Primary2");
        var badge=new Border {Content=mark,Style=(Style)Microsoft.Maui.Controls.Application.Current!.Resources["IconTile"]};
        badge.Loaded+=async(_,_)=>{if(!Motion.Reduced){mark.Scale=.85;await mark.ScaleToAsync(1,260,Easing.CubicOut);}};
        var header=new Grid {ColumnDefinitions={new(GridLength.Auto),new(GridLength.Star)},ColumnSpacing=12};header.Add(badge);
        header.Add(new VerticalStackLayout {Spacing=3,Children={Text(title,true),Text(detail)}},1);
        return new SurfaceCard {Margin=0,Content=new VerticalStackLayout {Spacing=16,Children={header,body}}};
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _appeared = true;
        _services.Ibox.ControlAttached += ControlAttached;
        AttachControl();
        await Refresh();
    }
    protected override void OnDisappearing()
    {
        _appeared = false;
        _services.Ibox.ControlAttached -= ControlAttached;
        if (_control is not null) { _control.Changed -= Changed; _control = null; }
        base.OnDisappearing();
    }
    private void ControlAttached(object? sender, EventArgs e) => MainThread.BeginInvokeOnMainThread(() => { if (_appeared) { AttachControl(); _ = Refresh(); } });
    private void AttachControl()
    {
        if (_control is not null) { _control.Changed -= Changed; }
        _control = _services.Ibox.Control;
        if (_control is not null) { _control.Changed += Changed; _allow.IsToggled = _control.AllowRemote; }
    }
    private void Changed(object? sender, EventArgs e) => MainThread.BeginInvokeOnMainThread(() => { if (!_family) { Devices(); } });
    private int _refreshVersion;
    private async Task Refresh()
    {
        var version=++_refreshVersion;var family=_family;
        await Run(async () =>
        {
            if (!_services.Ibox.SignedIn || _services.Ibox.Control is not { } control) { _status.Text = Tx("Sign in with Telegram to manage your devices and family.","برای مدیریت دستگاه‌ها و خانواده، اول با تلگرام وارد شو."); return; }
            if (family) { var result = await control.FamilyAsync(); Require(result); if(version==_refreshVersion) Families(result); }
            else { await control.RefreshAsync(); if(version==_refreshVersion) Devices(); }
        });
    }
    private void Devices()
    {
        if(_services.Ibox.Control is not { } control) return;
        var signature=string.Join("|",control.Devices.Select(d=>d.Sid+d.Detail+d.RemoteAllowed+d.ConnectedSince+d.LastCommandResult+string.Join(",",d.Configs.Select(c=>c.Id+c.Name))));
        if(signature==_deviceSignature && !_familyRendered) return;
        _deviceSignature=signature;_familyRendered=false;_body.Clear();
        _status.Text=control.Problem??Tx($"{control.Devices.Count} devices · {control.Devices.Count(d=>d.Online)} online",$"{control.Devices.Count} دستگاه · {control.Devices.Count(d=>d.Online)} آنلاین");
        if(control.Devices.Count==0) {_body.Add(Section("devices",Tx("No devices yet","هنوز دستگاهی ثبت نشده"),Tx("Sign into IBOX on another device with the same Telegram account.","روی دستگاه دیگر با همین حساب تلگرام وارد IBOX شو."),Text(Tx("Devices appear here after syncing.","بعد از همگام‌سازی، دستگاه‌ها همین‌جا نمایش داده می‌شوند."))));}
        foreach(var device in control.Devices)
        {
            var details=new VerticalStackLayout {Spacing=12};
            var state=Tx(device.Online?(device.Connected?"VPN connected":"Online · VPN off"):"Offline",device.Online?(device.Connected?"VPN متصل است":"آنلاین · VPN خاموش"):"آفلاین");
            var badge=Text(state,true);badge.FontSize=13;badge.SetDynamicResource(Label.TextColorProperty,device.Connected?"Success":"Text2");details.Add(badge);
            details.Add(Text(Tx("Current config: ","کانفیگ فعلی: ")+(device.ProfileName??Tx("None","انتخاب نشده"))));
            if(device.ConnectedSince is {} since && device.Connected) details.Add(Text(Tx("Connected since ","شروع اتصال: ")+since.ToLocalTime().ToString("g",CultureInfo.CurrentCulture)));
            if(device.Me) details.Add(Text(Tx("This is the device you're using. Manage its VPN from Home.","این همان دستگاهی است که الان استفاده می‌کنی. اتصالش را از صفحهٔ خانه کنترل کن.")));
            else
            {
                var picker=new Picker {Title=Tx("Choose a config on this device","یک کانفیگ روی این دستگاه انتخاب کن"),ItemsSource=device.Configs.Select(c=>c.Name).ToArray(),SelectedIndex=device.Configs.ToList().FindIndex(c=>c.Id==device.ProfileId)};
                details.Add(new SurfaceCard {IsInset=true,Content=new VerticalStackLayout {Spacing=4,Children={Text(Tx("Remote VPN connection","اتصال VPN از راه دور"),true),Text(Tx("Choose a config saved on this device, then connect. Disconnect only stops its VPN; the account stays signed in.","کانفیگ ذخیره‌شده روی این دستگاه را انتخاب کن و «اتصال» بزن. «قطع اتصال» فقط VPN را خاموش می‌کند و حساب وارد می‌ماند.")),picker}}});
                var connect=Action("Connect config",async()=>{if(picker.SelectedIndex<0 || picker.SelectedIndex>=device.Configs.Count){_status.Text=Tx("Choose a config first.","اول کانفیگ را انتخاب کن.");return;}Require(await control.CommandAsync(device.Sid,"connect",device.Configs[picker.SelectedIndex].Id));_status.Text=Tx("Command sent; waiting for confirmation.","فرمان ارسال شد؛ منتظر تأیید دستگاه هستیم.");});
                var disconnect=Action("Disconnect",async()=>{Require(await control.CommandAsync(device.Sid,"disconnect"));_status.Text=Tx("Disconnect sent; waiting for confirmation.","فرمان قطع ارسال شد؛ منتظر تأیید دستگاه هستیم.");});
                connect.IsEnabled=disconnect.IsEnabled=device.Online && device.RemoteAllowed;
                var actions=new Grid {ColumnDefinitions={new(GridLength.Star),new(GridLength.Star)},ColumnSpacing=8};actions.Add(connect);actions.Add(disconnect,1);details.Add(actions);
                if(!device.Online) details.Add(Text(Tx("This device is offline. Connection commands need it to be online.","دستگاه آفلاین است؛ برای اجرای فرمان اتصال باید آنلاین شود.")));
                else if(!device.RemoteAllowed) details.Add(Text(Tx("Enable remote control in IBOX on that device first.","ابتدا «کنترل از راه دور» را در IBOX همان دستگاه روشن کن.")));
                if(device.LastCommandResult is {Length:>0} result) details.Add(Text(Tx("Last command: ","نتیجهٔ آخرین فرمان: ")+CommandResult(result)));
                details.Add(Action("Sign out device",async()=>{if(await DisplayAlertAsync(Tx("Sign out device","خروج دستگاه"),Tx("Sign out ","دستگاه ")+device.Name+Tx(" from this account?"," از این حساب خارج شود؟"),Tx("Sign out","خروج"),Tx("Cancel","انصراف"))){Require(await _services.Ibox.Account.SessionsAsync(device.Sid));await control.RefreshAsync();}}));
            }
            _body.Add(Section(device.Platform=="Android"?"phone":"devices",device.Name+(device.Me?Tx(" · This device"," · همین دستگاه"):""),device.Platform,details));
        }
    }
    private string? _deviceSignature;
    private bool _familyRendered;
    private static string CommandResult(string result)=>result switch {"done"=>Tx("Applied","انجام شد"),"received"=>Tx("Received","دریافت شد"),"connection_failed"=>Tx("Connection failed","اتصال ناموفق بود"),"rejected"=>Tx("Not permitted","اجازهٔ اجرا داده نشد"),_=>Tx("Could not complete","انجام نشد")};

    private void Families(ApiResult response)
    {
        _body.Clear();_familyRendered=true;
        var families = (response.Body?["families"] as JsonArray ?? []).OfType<JsonObject>().ToArray();
        _status.Text=Tx($"{families.Length} linked families",$"{families.Length} خانوادهٔ متصل");
        if (families.Length == 0) { _body.Add(Section("user",Tx("Your Nex Family","خانوادهٔ Nex تو"),Tx("No family is linked to this account.","هنوز خانواده‌ای به این حساب متصل نیست."),Text(Tx("Ask your provider to enable Family access. Available actions follow your assigned permissions.","از پشتیبانی بخواه دسترسی خانواده را فعال کند. کنترل‌ها مطابق مجوز حسابت نمایش داده می‌شوند.")))); }
        foreach (var family in families)
        {
            var id = family["id"]?.ToString() ?? "";
            var permissions = family["permissions"] as JsonObject ?? new JsonObject();
            var manage = permissions["manage"]?.GetValue<bool>() == true;
            var card = new VerticalStackLayout { Spacing = 12 };
            card.Add(Text(manage?Tx("You manage this family","مدیریت این خانواده با توست"):Tx("Member access · view only","دسترسی عضو · فقط مشاهده"),true));
            card.Add(Text(Tx("Family usage: ","مصرف خانواده: ")+Volume(family["used"])+" / "+Volume(family["total"],true)+Tx(" · Owner: "," · سرپرست: ")+family["owner"]));
            if (manage) { card.Add(Action("Rename family", async () => { var name = await DisplayPromptAsync(Tx("Family name","نام خانواده"), Tx("Name:","نام:"), initialValue: family["name"]?.ToString()); if (!string.IsNullOrWhiteSpace(name)) { await Family(new { action = "rename", id, name }); } })); }
            foreach (var member in (family["members"] as JsonArray ?? []).OfType<JsonObject>())
            {
                var key = member["key"]?.ToString() ?? "";
                var memberBody=new VerticalStackLayout {Spacing=10};
                memberBody.Add(Text(member["username"]?.ToString() ?? key, true));
                memberBody.Add(Text(Tx("Used: ","مصرف: ")+Volume(member["used"])+Tx(" · Limit: "," · سقف: ")+Volume(member["cap"],true)));
                if(double.TryParse(member["cap"]?.ToString(),out var capBytes) && capBytes>0 && double.TryParse(member["used"]?.ToString(),out var usedBytes)) memberBody.Add(new ProgressBar {Progress=Math.Clamp(usedBytes/capBytes,0,1)});
                if (manage)
                {
                    memberBody.Add(Text(Tx("Copy the link to set up another device. A usage limit applies to this member, not the whole family.","با کپی لینک، دستگاه دیگری را تنظیم کن. سقف مصرف فقط برای همین عضو است، نه کل خانواده.")));
                    memberBody.Add(Action("Copy subscription link", () => Family(new { action = "member_link", id, username = key })));
                    memberBody.Add(Action("Set cap", async () => { var value = await DisplayPromptAsync(Tx("Member cap","سقف مصرف عضو"), Tx("GB (0 = no member cap):","حجم به گیگابایت؛ صفر یعنی بدون سقف اختصاصی:"), keyboard: Keyboard.Numeric); if (value is not null) { var cap = AccountInput.Gigabytes(value, allowZero: true); await Family(new { action = "cap", id, username = key, cap_gb = cap }); } }));
                    if (member["owner"]?.GetValue<bool>() != true) { memberBody.Add(Action("Remove member", async () => { if (await DisplayAlertAsync(Tx("Remove member","حذف عضو"), Tx("Remove ","عضو ")+key+Tx(" from this family?"," از خانواده حذف شود؟"),Tx("Remove","حذف"),Tx("Cancel","انصراف"))) { await Family(new { action = "remove", id, username = key }); } })); }
                }
                card.Add(new SurfaceCard {IsInset=true,Content=memberBody});
            }
            if (manage)
            {
                card.Add(Action("Add my Nex account", async () => { var username = await DisplayPromptAsync(Tx("Add member","افزودن عضو"), Tx("Nex username linked to your Telegram account:","نام کاربری Nex متصل به تلگرام خودت:")); if (!string.IsNullOrWhiteSpace(username)) { await Family(new { action = "add", id, username }); } }));
                if (permissions["create_account"]?.GetValue<bool>() == true)
                {
                    var backend = new Picker { Title = Tx("Country / backend","کشور سرویس"), ItemsSource = (permissions["backends"] as JsonArray ?? []).Select(x => x?.ToString() ?? "").ToArray(), SelectedIndex = 0 }; card.Add(backend);
                    card.Add(Action("Create family account", async () => { var value = await DisplayPromptAsync(Tx("Create account","ساخت حساب"), Tx("Volume in GB (within your provider's grant):","حجم به گیگابایت، در محدودهٔ مجوز سرویس‌دهنده:"), keyboard: Keyboard.Numeric); if (value is not null) { var cap = AccountInput.Gigabytes(value, allowZero: false); await Family(new { action = "create_account", id, backend = backend.SelectedItem?.ToString(), cap_gb = cap }); } }));
                }
                else { card.Add(Text(Tx("Your provider must allow creating accounts. You can still manage existing members.","ساخت حساب جدید نیاز به اجازهٔ سرویس‌دهنده دارد؛ اعضای موجود همچنان قابل مدیریت هستند."))); }
            }
            _body.Add(Section("user",family["name"]?.ToString()??Tx("Nex Family","خانوادهٔ Nex"),Tx("Shared usage and member access","مصرف مشترک و دسترسی اعضا"),card));
        }
    }
    private async Task Family(object request) { var result = await _services.Ibox.Control!.FamilyAsync(request); Require(result); if (result.Body?["link"]?.ToString() is { Length: > 0 } link) { await Clipboard.Default.SetTextAsync(link); _status.Text = Tx("Subscription link copied.","لینک اشتراک کپی شد."); } else { Families(result); _status.Text = Tx("Family updated.","خانواده به‌روز شد."); } }
    private async Task Run(Func<Task> work) { try { await work(); } catch (Exception e) when (e is not OutOfMemoryException) { _status.Text = JackiVpn.Security.SecretRedactor.Redact(e.Message); } }
    private View Action(string label, Func<Task> work)
    {
        var caption=Caption(label);
        if(label=="Refresh")
        {
            var refresh=new Border {Style=(Style)Microsoft.Maui.Controls.Application.Current!.Resources["IconAction"],Content=new Icon {Name="refresh",Size=20}};
            SemanticProperties.SetDescription(refresh,caption);
            var tap=new TapGestureRecognizer();tap.Tapped+=async(_,_)=>{refresh.IsEnabled=false;try {await Run(work);}finally {refresh.IsEnabled=true;}};refresh.GestureRecognizers.Add(tap);return refresh;
        }
        var button=new Button {Text=caption,FontSize=13,HorizontalOptions=LayoutOptions.Fill,Padding=new Thickness(42,8)};
        var icon=new Icon {Name=label switch {"Refresh"=>"refresh","Connect config"=>"power","Disconnect"=>"power","Sign out device"=>"logout","Copy subscription link"=>"copy","Set cap"=>"chart","Remove member"=>"trash","Rename family"=>"edit","Phone notification bridge"=>"phone",_=>"plus"},Size=18,InputTransparent=true,HorizontalOptions=L.IsPersian?LayoutOptions.End:LayoutOptions.Start,Margin=new Thickness(12,0),VerticalOptions=LayoutOptions.Center};
        var row=new Grid {FlowDirection=FlowDirection.LeftToRight,Children={button,icon}};button.FlowDirection=L.Flow;
        button.Clicked+=async(_,_)=>{row.IsEnabled=false;try {if(!Motion.Reduced) {icon.Scale=.85;_ = icon.ScaleToAsync(1,230,Easing.CubicOut);}await Run(work);}finally {row.IsEnabled=true;}};
        SemanticProperties.SetDescription(button,caption);return row;
    }
    private static string Caption(string key)=>key switch
    {
        "Refresh"=>Tx("Refresh","تازه‌سازی"),"Phone notification bridge"=>Tx("Set up phone link","تنظیم پل گوشی"),
        "Connect config"=>Tx("Connect","اتصال"),"Disconnect"=>Tx("Disconnect","قطع اتصال"),"Sign out device"=>Tx("Sign out device","خروج دستگاه"),
        "Copy subscription link"=>Tx("Copy subscription","کپی لینک اشتراک"),"Set cap"=>Tx("Set usage limit","تعیین سقف مصرف"),"Remove member"=>Tx("Remove member","حذف عضو"),
        "Rename family"=>Tx("Rename family","تغییر نام خانواده"),"Add my Nex account"=>Tx("Add existing account","افزودن حساب موجود"),"Create family account"=>Tx("Create account","ساخت حساب جدید"),_=>key
    };
    private static Label Text(string value, bool heading = false) => new() { Text = value, LineBreakMode = LineBreakMode.WordWrap, FontAttributes = heading ? FontAttributes.Bold : FontAttributes.None, FontSize = heading ? 17 : 13 };

    private static void Require(ApiResult result) { if (!result.Ok) { throw new InvalidOperationException(result.Error); } }
    private static string Volume(JsonNode? value, bool unlimited = false) => long.TryParse(value?.ToString(), out var bytes) ? bytes == 0 && unlimited ? "∞" : $"{bytes / 1073741824d:0.##} GB" : Tx("Not reported","گزارش نشده");
}
