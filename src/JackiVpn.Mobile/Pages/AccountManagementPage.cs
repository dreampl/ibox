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
    private readonly VerticalStackLayout _body=new() {Spacing=8};
    private readonly Label _status=new() {FontSize=12};
    private readonly ToggleSwitch _allow=new();
    private readonly BottomSheetHost _sheet=new();
    private readonly SegmentedControl _categories;
    private readonly View _permission;
    private AccountControl? _control;
    private bool _family,_appeared;
    private int _refreshVersion;
    private string? _deviceSignature;
    private static string Tx(string en,string fa)=>L.IsPersian?fa:en;

    public AccountManagementPage(MobileServices services)
    {
        _services=services;Title=Tx("My account","حساب من");FlowDirection=L.Flow;Shell.SetNavBarIsVisible(this,true);
        SetDynamicResource(BackgroundColorProperty,"Bg");
        _allow.IsToggled=services.Ibox.Control?.AllowRemote==true;
        _allow.PropertyChanged+=(_,e)=>{if(e.PropertyName==nameof(ToggleSwitch.IsToggled) && services.Ibox.Control is {} c)c.AllowRemote=_allow.IsToggled;};
        _categories=new SegmentedControl {Items=L.IsPersian?new[]{"دستگاه‌ها","خانوادهٔ Nex"}:new[]{"Devices","Nex Family"}};
        var permission=new Grid {ColumnDefinitions={new(GridLength.Auto),new(GridLength.Star),new(GridLength.Auto)},ColumnSpacing=10};
        permission.Add(new Icon {Name="shield",Size=21});permission.Add(Text(Tx("Allow remote control","اجازهٔ کنترل این دستگاه")),1);permission.Add(_allow,2);
        _permission=new SurfaceCard {Padding=new Thickness(14,10),Margin=0,Content=permission,IsVisible=services.Ibox.SignedIn};
        _categories.PropertyChanged+=async(_,e)=>{if(e.PropertyName!=nameof(SegmentedControl.SelectedIndex))return;_family=_categories.SelectedIndex==1;_permission.IsVisible=!_family && services.Ibox.SignedIn;_deviceSignature=null;await Refresh();};
        var header=new Grid {ColumnDefinitions={new(GridLength.Star),new(GridLength.Auto),new(GridLength.Auto)},ColumnSpacing=8};
        header.Add(new PageHeading {Title=Tx("My account","حساب من"),Subtitle=Tx("Devices and family","دستگاه‌ها و خانواده")});
        header.Add(SmallAction("refresh",Tx("Refresh","تازه‌سازی"),Refresh),1);
        header.Add(SmallAction("info",Tx("How to manage","راهنمای مدیریت"),HelpAsync),2);
        var root=new VerticalStackLayout {Padding=new Thickness(18,12,18,28),Spacing=12};
        root.Add(header);root.Add(_categories);root.Add(_permission);
        root.Add(Text(Tx("Tap, hold or swipe a row to manage it.","برای مدیریت، ردیف را لمس کن، نگه دار یا بکش.")));
        _status.SetDynamicResource(Label.TextColorProperty,"Text2");root.Add(_status);root.Add(_body);
        root.Add(Row("phone",Tx("Phone notifications","اعلان‌های گوشی"),Tx("Optional IBAR link","پل اختیاری IBAR"),async()=>await Navigation.PushAsync(new PhoneSharingPage(_services))));
        Content=new Grid {Children={new ScrollView {Content=root},_sheet}};
    }
    protected override async void OnAppearing()
    {
        base.OnAppearing();_appeared=true;_services.Ibox.ControlAttached+=ControlAttached;AttachControl();await Refresh();
    }
    protected override void OnDisappearing()
    {
        _appeared=false;_refreshVersion++;_services.Ibox.ControlAttached-=ControlAttached;
        if(_control is not null){_control.Changed-=Changed;_control=null;}base.OnDisappearing();
    }
    protected override bool OnBackButtonPressed() {if(_sheet.IsOpen){_=_sheet.HideAsync();return true;}return base.OnBackButtonPressed();}
    private void ControlAttached(object? sender,EventArgs e)=>MainThread.BeginInvokeOnMainThread(()=>{if(_appeared){AttachControl();_ = Refresh();}});
    private void AttachControl()
    {
        if(_control is not null)_control.Changed-=Changed;
        _control=_services.Ibox.Control;
        if(_control is not null){_control.Changed+=Changed;_allow.IsToggled=_control.AllowRemote;}
    }
    private void Changed(object? sender,EventArgs e)=>MainThread.BeginInvokeOnMainThread(()=>{if(_appeared && !_family && !_sheet.IsOpen)Devices();});
    private async Task Refresh()
    {
        var version=++_refreshVersion;var family=_family;
        await Run(async()=>
        {
            if(!_services.Ibox.SignedIn || _control is not {} control){_body.Clear();_status.Text=Tx("Sign in with Telegram to see your devices and family.","با تلگرام وارد شو تا دستگاه‌ها و خانواده‌ات نمایش داده شوند.");return;}
            if(family){var result=await control.FamilyAsync();Require(result);if(version==_refreshVersion)Families(result);}
            else {await control.RefreshAsync();if(version==_refreshVersion)Devices();}
        });
    }
    private void Devices()
    {
        if(_control is not {} control)return;
        var signature=string.Join("|",control.Devices.Select(d=>d.Detail+d.Me+d.RemoteAllowed+d.ConnectedSince+d.LastCommandResult));
        if(signature==_deviceSignature)return;_deviceSignature=signature;_body.Clear();
        _status.Text=control.Problem??Tx($"{control.Devices.Count(d=>d.Online)} online",$"{control.Devices.Count(d=>d.Online)} دستگاه آنلاین");
        if(control.Devices.Count==0)_body.Add(Text(Tx("Sign into IBOX on another device using the same Telegram account.","روی دستگاه دیگر با همین تلگرام وارد IBOX شو.")));
        foreach(var device in control.Devices)
        {
            var title=device.Name+(device.Me?Tx(" · This device"," · این دستگاه"):"");
            var state=device.Connected?Tx("VPN on","VPN روشن"):device.Online?Tx("Online","آنلاین"):Tx("Offline","آفلاین");
            var detail=state+" · "+(device.ProfileName??device.Platform);
            _body.Add(Row(device.Platform=="Android"?"phone":"devices",title,detail,()=>DeviceSheet(device)));
        }
    }
    private async Task DeviceSheet(AccountDevice device)
    {
        if(_sheet.IsOpen)return;
        var content=new VerticalStackLayout {Spacing=12,Padding=new Thickness(18,4)};
        content.Add(Text(device.ProfileName??Tx("No config selected","کانفیگ انتخاب نشده")));
        if(device.ConnectedSince is {} since && device.Connected)content.Add(Text(Tx("Connected since ","شروع اتصال: ")+since.ToLocalTime().ToString("g",CultureInfo.CurrentCulture)));
        if(device.Me)content.Add(Text(Tx("Control this device's VPN from Home. The switch above lets your other devices control it.","اتصال این دستگاه را از خانه کنترل کن. کلید بالای فهرست، اجازهٔ کنترلش از دستگاه‌های دیگرت را می‌دهد.")));
        else if(_control is {} control)
        {
            var picker=new Picker {Title=Tx("Choose config","انتخاب کانفیگ"),ItemsSource=device.Configs.Select(c=>c.Name).ToArray(),SelectedIndex=device.Configs.ToList().FindIndex(c=>c.Id==device.ProfileId)};
            content.Add(picker);
            var connect=Action("power",Tx("Connect config","اتصال کانفیگ"),async()=>{if(picker.SelectedIndex<0 || picker.SelectedIndex>=device.Configs.Count){_status.Text=Tx("Choose a config first.","اول کانفیگ را انتخاب کن.");return;}Require(await control.CommandAsync(device.Sid,"connect",device.Configs[picker.SelectedIndex].Id));Queued();});
            var disconnect=Action("power",Tx("Disconnect VPN","قطع اتصال VPN"),async()=>{Require(await control.CommandAsync(device.Sid,"disconnect"));Queued();});
            connect.IsEnabled=disconnect.IsEnabled=device.Online && device.RemoteAllowed;content.Add(connect);content.Add(disconnect);
            if(!device.Online)content.Add(Text(Tx("The device must be online to receive commands.","برای دریافت فرمان، دستگاه باید آنلاین باشد.")));
            else if(!device.RemoteAllowed)content.Add(Text(Tx("Enable remote control in IBOX on that device first.","اول اجازهٔ کنترل را در IBOX همان دستگاه روشن کن.")));
            content.Add(Action("logout",Tx("Sign out of account","خروج از حساب"),async()=>{if(await DisplayAlertAsync(Tx("Sign out device","خروج دستگاه"),Tx("Sign out ","دستگاه ")+device.Name+Tx("? This also stops its VPN."," خارج شود؟ اتصال VPN آن هم قطع می‌شود."),Tx("Sign out","خروج"),Tx("Cancel","انصراف"))){Require(await _services.Ibox.Account.SessionsAsync(device.Sid));await control.RefreshAsync();_deviceSignature=null;Devices();}},true));
        }
        await _sheet.ShowAsync(content,device.Name);if(!_family){_deviceSignature=null;Devices();}
    }
    private void Queued()=>_status.Text=Tx("Command sent; waiting for the device.","فرمان ارسال شد؛ منتظر دستگاه هستیم.");
    private void Families(ApiResult response)
    {
        _body.Clear();_deviceSignature=null;
        var families=(response.Body?["families"] as JsonArray??[]).OfType<JsonObject>().ToArray();
        _status.Text=families.Length==0?Tx("No family is linked to this account.","خانواده‌ای به این حساب متصل نیست."):Tx(families.Length==1?"1 family":$"{families.Length} families",$"{families.Length} خانواده");
        foreach(var family in families)
        {
            var members=(family["members"] as JsonArray??[]).OfType<JsonObject>().ToArray();
            var card=new VerticalStackLayout {Spacing=8};
            card.Add(Row("user",family["name"]?.ToString()??"Nex Family",Volume(family["used"])+" / "+Volume(family["total"],true),()=>FamilySheet(family),true));
            foreach(var member in members)card.Add(Row("user",member["username"]?.ToString()??member["key"]?.ToString()??"",Volume(member["used"])+" / "+Volume(member["cap"],true),()=>MemberSheet(family,member),true));
            _body.Add(new SurfaceCard {Margin=0,Padding=8,Content=card});
        }
    }
    private async Task MemberSheet(JsonObject family,JsonObject member)
    {
        if(_sheet.IsOpen)return;
        var id=family["id"]?.ToString()??"";var key=member["key"]?.ToString()??"";
        var content=new VerticalStackLayout {Spacing=12,Padding=new Thickness(18,4)};
        content.Add(Text(Tx("Usage / personal limit","مصرف / سقف اختصاصی"),true));content.Add(Text(Volume(member["used"])+" / "+Volume(member["cap"],true)));
        if(double.TryParse(member["cap"]?.ToString(),out var cap) && cap>0 && double.TryParse(member["used"]?.ToString(),out var used))content.Add(new ProgressBar {Progress=Math.Clamp(used/cap,0,1)});
        if(family["permissions"]?["manage"]?.GetValue<bool>()==true)
        {
            content.Add(Action("copy",Tx("Copy subscription link","کپی لینک اشتراک"),()=>Family(new {action="member_link",id,username=key})));
            content.Add(Action("chart",Tx("Set usage limit","تعیین سقف مصرف"),async()=>{var value=await JackiVpn.Mobile.Controls.Sheets.PromptAsync(Tx("Personal limit","سقف اختصاصی"),Tx("GB; 0 means unlimited within the family allowance.","حجم به گیگابایت؛ صفر یعنی بدون سقف اختصاصی در سهمیهٔ خانواده."),keyboard:Keyboard.Numeric);if(value is not null)await Family(new {action="cap",id,username=key,cap_gb=AccountInput.Gigabytes(value,true)});}));
            if(member["owner"]?.GetValue<bool>()!=true)content.Add(Action("trash",Tx("Remove member","حذف عضو"),async()=>{if(await DisplayAlertAsync(Tx("Remove member","حذف عضو"),Tx("Remove ","عضو ")+key+Tx(" from this family?"," از خانواده حذف شود؟"),Tx("Remove","حذف"),Tx("Cancel","انصراف")))await Family(new {action="remove",id,username=key});},true));
        }
        else content.Add(Text(Tx("Only the family manager can change limits and members.","تغییر اعضا و سقف مصرف در اختیار مدیر خانواده است.")));
        await _sheet.ShowAsync(content,member["username"]?.ToString()??key);
    }
    private async Task FamilySheet(JsonObject family)
    {
        if(_sheet.IsOpen)return;
        var id=family["id"]?.ToString()??"";var permissions=family["permissions"] as JsonObject??new JsonObject();
        var content=new VerticalStackLayout {Spacing=12,Padding=new Thickness(18,4)};
        content.Add(Text(Tx("Family owner: ","سرپرست خانواده: ")+family["owner"]));
        if(permissions["manage"]?.GetValue<bool>()==true)
        {
            content.Add(Action("edit",Tx("Rename family","تغییر نام خانواده"),async()=>{var name=await JackiVpn.Mobile.Controls.Sheets.PromptAsync(Tx("Family name","نام خانواده"),Tx("Name","نام"),initialValue:family["name"]?.ToString());if(!string.IsNullOrWhiteSpace(name))await Family(new {action="rename",id,name});}));
            content.Add(Action("plus",Tx("Add existing account","افزودن حساب موجود"),async()=>{var username=await JackiVpn.Mobile.Controls.Sheets.PromptAsync(Tx("Add member","افزودن عضو"),Tx("Your Nex username linked to Telegram","نام کاربری Nex متصل به تلگرام خودت"));if(!string.IsNullOrWhiteSpace(username))await Family(new {action="add",id,username});}));
            if(permissions["create_account"]?.GetValue<bool>()==true)
            {
                var backends=(permissions["backends"] as JsonArray??[]).Select(x=>x?.ToString()??"").Where(x=>x.Length>0).ToArray();
                var backend=new Picker {Title=Tx("Country","کشور"),ItemsSource=backends,SelectedIndex=backends.Length>0?0:-1};content.Add(backend);
                var create=Action("plus",Tx("Create account","ساخت حساب"),async()=>{if(backend.SelectedItem is not string selected)return;var value=await JackiVpn.Mobile.Controls.Sheets.PromptAsync(Tx("New account","حساب جدید"),Tx("GB within your provider's allowance","حجم به گیگابایت، در سهمیهٔ مجاز سرویس‌دهنده"),keyboard:Keyboard.Numeric);if(value is not null)await Family(new {action="create_account",id,backend=selected,cap_gb=AccountInput.Gigabytes(value,false)});});create.IsEnabled=backends.Length>0;content.Add(create);
            }
            else content.Add(Text(Tx("Creating accounts needs your provider's permission.","ساخت حساب جدید به اجازهٔ سرویس‌دهنده نیاز دارد.")));
        }
        else content.Add(Text(Tx("Your account has view-only family access.","دسترسی خانوادهٔ این حساب فقط مشاهده است.")));
        await _sheet.ShowAsync(content,family["name"]?.ToString()??"Nex Family");
    }
    private async Task Family(object request)
    {
        if(_control is null)return;var result=await _control.FamilyAsync(request);Require(result);
        if(result.Body?["link"]?.ToString() is {Length:>0} link){await Clipboard.Default.SetTextAsync(link);_status.Text=Tx("Link copied.","لینک کپی شد.");}
        else {Families(result);_status.Text=Tx("Updated.","به‌روز شد.");}
    }
    private View Row(string icon,string title,string detail,Func<Task> action,bool inset=false)
    {
        var labels=new VerticalStackLayout {Spacing=3,VerticalOptions=LayoutOptions.Center,Children={Text(title,true),Text(detail)}};
        var grid=new Grid {ColumnDefinitions={new(GridLength.Auto),new(GridLength.Star),new(GridLength.Auto)},ColumnSpacing=12};
        grid.Add(new Icon {Name=icon,Size=22});grid.Add(labels,1);grid.Add(new Icon {Name="chevron",Size=16},2);
        var row=new SurfaceCard {IsInset=inset,Margin=0,Padding=new Thickness(14,12),Content=grid};
        var tap=new TapGestureRecognizer();tap.Tapped+=async(_,_)=>await Run(action);row.GestureRecognizers.Add(tap);HoldGesture.Attach(row,()=>Run(action));
        SemanticProperties.SetDescription(row,title+". "+detail+". "+Tx("Tap or hold to manage.","برای مدیریت لمس کن یا نگه دار."));
        SwipeItems Items()
        {
            var item=new SwipeItem {Text=Tx("Manage","مدیریت"),BackgroundColor=Rtl.Res("PrimarySoft")};item.Invoked+=async(_,_)=>await Run(action);
            var items=new SwipeItems {Mode=SwipeMode.Reveal};items.Add(item);return items;
        }
        return new SwipeView {Content=row,LeftItems=Items(),RightItems=Items()};
    }
    private View Action(string icon,string title,Func<Task> work,bool danger=false)
    {
        var button=new Button {Text=title,Padding=new Thickness(42,8),FontSize=13};if(danger)button.SetDynamicResource(Button.TextColorProperty,"Danger");
        var mark=new Icon {Name=icon,Size=19,InputTransparent=true,HorizontalOptions=L.IsPersian?LayoutOptions.End:LayoutOptions.Start,Margin=new Thickness(14,0)};
        var grid=new Grid {FlowDirection=FlowDirection.LeftToRight,Children={button,mark}};button.FlowDirection=L.Flow;
        button.Clicked+=async(_,_)=>{grid.IsEnabled=false;try{await _sheet.HideAsync();await Run(work);}finally{grid.IsEnabled=true;}};return grid;
    }
    private View SmallAction(string icon,string name,Func<Task> action)
    {
        var button=new Border {Style=(Style)Microsoft.Maui.Controls.Application.Current!.Resources["IconAction"],Content=new Icon {Name=icon,Size=20}};
        SemanticProperties.SetDescription(button,name);var tap=new TapGestureRecognizer();tap.Tapped+=async(_,_)=>await Run(action);button.GestureRecognizers.Add(tap);return button;
    }
    private Task HelpAsync()=>DisplayAlertAsync(Tx("Account controls","کنترل حساب"),Tx("Tap, hold or swipe a device to choose a saved config, connect or disconnect. Signing out removes its account session and stops its VPN. The switch allows your other devices to control this device. Family members have their own usage limits; changes require manager access.","روی دستگاه لمس کن، نگه دار یا بکش تا کانفیگ را انتخاب و وصل یا قطع کنی. خروج از حساب، نشست آن دستگاه و اتصالش را پایان می‌دهد. کلید بالای فهرست اجازه می‌دهد دستگاه‌های دیگرت این دستگاه را کنترل کنند. سقف مصرف هر عضو خانواده جداست؛ تغییر آن نیاز به دسترسی مدیر دارد."),Tx("Got it","متوجه شدم"));
    private async Task Run(Func<Task> work){try{await work();}catch(Exception ex) when(ex is not OutOfMemoryException){_status.Text=JackiVpn.Security.SecretRedactor.Redact(ex.Message);}}
    private static Label Text(string text,bool heading=false)=>new() {Text=text,FontFamily=heading?"OpenSansSemibold":"OpenSansRegular",FontSize=heading?14:12,LineBreakMode=LineBreakMode.TailTruncation,MaxLines=heading?1:2,VerticalOptions=LayoutOptions.Center};
    internal static Border Section(string icon,string title,string detail,View body)=>new SurfaceCard {Margin=0,Content=new VerticalStackLayout {Spacing=12,Children={new HorizontalStackLayout {Spacing=10,Children={new Icon {Name=icon,Size=22},Text(title,true)}},Text(detail),body}}};
    private static void Require(ApiResult result){if(!result.Ok)throw new InvalidOperationException(result.Error);}
    private static string Volume(JsonNode? value,bool unlimited=false)=>long.TryParse(value?.ToString(),out var bytes)?bytes==0 && unlimited?"∞":$"{bytes/1073741824d:0.##} GB":Tx("Not reported","گزارش نشده");
}
