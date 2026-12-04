using System.ComponentModel;
using JackiVpn.Mobile.Controls;
using JackiVpn.Mobile.Localization;
using JackiVpn.Mobile.ViewModels;
using Microsoft.Maui.Controls.Shapes;

namespace JackiVpn.Mobile.Views;

public partial class HomeView : ContentView
{
    private readonly HomeViewModel _vm;
    private Application.Account.AccountControl? _deviceControl;
    private bool _viewLoaded;
    private bool _wasConnected;
    private bool _hadActivity;
    private bool _hadError;
    private (PowerVisual, string)? _look;

    public HomeView(HomeViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
        DownloadValue.HorizontalTextAlignment=UploadValue.HorizontalTextAlignment=L.IsPersian?TextAlignment.End:TextAlignment.Start;
        vm.ServerPickerRequested = ShowServerPickerAsync;
        Power.Tapped += OnPowerTapped;
        HoldGesture.Attach(InfoCard,ShowDetailsAsync);
        SizeChanged+=(_,_)=>FitHome();
        HeroCard.SizeChanged+=(_,_)=>FitHome();
        Power.SizeChanged+=(_,_)=>PositionGlobe();
        Hero.SizeChanged+=(_,_)=>PositionGlobe();
        SemanticProperties.SetHint(InfoCard,L.IsPersian?"برای جزئیات کامل نگه دارید":"Hold for full server details");

#if ANDROID
        // Equal-width digits: the centred timer must not wobble sideways as the seconds change.
        BigText.HandlerChanged += (_, _) =>
        {
            if (BigText.Handler?.PlatformView is Android.Widget.TextView tv)
            {
                tv.FontFeatureSettings = "tnum";
            }
        };
#endif
        Loaded += (_, _) =>
        {
            _viewLoaded = true;
            if (Services.MobileServices.Instance is { } s) { s.Ibox.AvatarChanged += OnAvatarChanged; s.Ibox.ControlAttached += OnControlAttached; }
            RefreshAvatar();
            AttachDeviceControl();
            vm.PropertyChanged += OnChanged;
            vm.CountriesChanged+=OnCountriesChanged;
            _wasConnected = vm.IsConnected;
            _hadActivity = vm.HasActivity;
            Apply(animate: false);
            RenderCountries();
        };
        Unloaded += (_, _) =>
        {
            _viewLoaded = false;
            vm.PropertyChanged -= OnChanged;
            vm.CountriesChanged-=OnCountriesChanged;
            if (Services.MobileServices.Instance is { } s) { s.Ibox.AvatarChanged -= OnAvatarChanged; s.Ibox.ControlAttached -= OnControlAttached; }
            if (_deviceControl is not null) { _deviceControl.Changed -= OnDevicesChanged; _deviceControl = null; }
        };
    }

    public void SetActive(bool active) { Power.SetActive(active);Globe.SetActive(active);_vm.SetVisible(active); }
    private void FitHome()
    {
        var shortScreen=Height>0 && Height<740;
        var compact=Height>0 && Height<620;
        HeroCard.Padding=compact?0:12;
        HomeLayout.Padding=new Thickness(22,8,22,compact?96:108);
        LocationPicker.Padding=compact?new Thickness(4,0):new Thickness(4,6);
        TransferCard.Padding=compact?new Thickness(12,8):new Thickness(14,10);
        InfoCard.Padding=compact?new Thickness(12,8):new Thickness(16,12);
        StatusLine.FontSize=compact?12:14;
        StatusIcon.IsVisible=!compact;
        Hero.Spacing=shortScreen?4:8;
        BigText.FontSize=compact?26:shortScreen?34:39;
        HomeLayout.RowSpacing=shortScreen?8:12;
        if(HeroCard.Height<=0 || HeroCard.Width<=0) {return;}
        var children=Hero.Children.OfType<View>().Where(v=>v.IsVisible).ToArray();
        var width=Math.Max(1,HeroCard.Width-HeroCard.Padding.HorizontalThickness);
        var occupied=children.Where(v=>v!=Power).Sum(v=>((IView)v).Measure(width,double.PositiveInfinity).Height);
        var available=HeroCard.Height-HeroCard.Padding.VerticalThickness-occupied-(children.Length-1)*Hero.Spacing-Power.Margin.VerticalThickness-4;
        var size=Math.Clamp(available,112,216);
        if(Math.Abs(Power.HeightRequest-size)>.5) {Power.WidthRequest=Power.HeightRequest=size;}
    }
    private void PositionGlobe()
    {
        double x=Power.Width/2,y=Power.Height/2;
        for(Element? node=Power;node is VisualElement view && node!=this;node=node.Parent) {x+=view.X;y+=view.Y;}
        Globe.SetCenter(new Point(x,y));
    }
    private async void OnLocationTapped(object? sender,TappedEventArgs e)
    {
        try
        {
        if(_vm.Countries.Count>1)
        {
            var choices=_vm.Countries.Select(c=>(c.Code,c.Label,"globe",false)).ToArray();
            var selected=await Sheets.ActionsAsync(_vm.CountryPrompt,choices);
            if(selected is not null && _vm.Countries.Any(c=>c.Code==selected)) {await _vm.ConnectCountryAsync(selected);}
        }
        else {await ShowServerPickerAsync();}
        }
        catch(Exception ex) when(ex is not OutOfMemoryException) {_vm.ReportUnexpected(ex);}
    }
    public Task AppearAsync() => _vm.RefreshCountriesAsync();
    private void OnCountriesChanged(object? sender,EventArgs e)=>MainThread.BeginInvokeOnMainThread(RenderCountries);
    private void RenderCountries()
    {
        CountryChoices.Children.Clear();
        foreach(var country in _vm.Countries)
        {
            var button=new Button { Text=country.Label, FontSize=12, CornerRadius=14, HeightRequest=44, Padding=new Thickness(10,0), Margin=new Thickness(0,0,6,0), BackgroundColor=Rtl.Res(_vm.SelectedCountry==country.Code?"PrimarySoft":"Surface2"), TextColor=Rtl.Res("Text"), BorderWidth=_vm.SelectedCountry==country.Code?1.5:0, BorderColor=Rtl.Res("Primary2") };
            SemanticProperties.SetDescription(button,country.Name);
            button.IsEnabled=!_vm.IsBusy;
            button.Clicked+=async(_,_)=>{ try { await _vm.ConnectCountryAsync(country.Code); } catch(Exception ex) when(ex is not OutOfMemoryException) { _vm.ReportUnexpected(ex); } };
            CountryChoices.Children.Add(button);
        }
    }
    private async Task ShowDetailsAsync()
    {
        if(FocusOverlay.Current is not { IsOpen:false } overlay) { return; }
        CardContents.Children.Remove(InfoDetails);InfoDetails.IsVisible=true;InfoDetails.BindingContext=_vm;
        var scroll=new ScrollView { Content=InfoDetails, MaximumHeightRequest=Math.Max(220,Height*.65) };
        try { await overlay.ShowAsync(scroll); }
        finally { scroll.Content=null;InfoDetails.IsVisible=false;CardContents.Children.Add(InfoDetails); }
    }

    private void OnControlAttached(object? sender, EventArgs e) => MainThread.BeginInvokeOnMainThread(AttachDeviceControl);
    private void AttachDeviceControl()
    {
        if (!_viewLoaded) { return; }
        if (_deviceControl is not null) { _deviceControl.Changed -= OnDevicesChanged; }
        _deviceControl = Services.MobileServices.Instance?.Ibox.Control;
        if (_deviceControl is not null) { _deviceControl.Changed += OnDevicesChanged; }
        RefreshDevices();
    }
    private void OnDevicesChanged(object? sender, EventArgs e) => MainThread.BeginInvokeOnMainThread(RefreshDevices);
    private void RefreshDevices()
    {
        AccountDevices.Children.Clear();
        var services = Services.MobileServices.Instance;
        foreach (var device in services?.Ibox.Control?.Devices.Where(d => d.Connected) ?? [])
        {
            var icon = new Controls.Icon { Name = device.Platform == "Android" ? "phone" : "devices", Color = Color.FromArgb("#30D17D"), Size = 22, WidthRequest = 40, HeightRequest = 40 };
            SemanticProperties.SetDescription(icon, device.Tooltip);
            var tap = new TapGestureRecognizer();
            tap.Tapped += async (_, _) => { if (services is not null) { await Shell.Current.Navigation.PushAsync(new Pages.AccountManagementPage(services)); } };
            icon.GestureRecognizers.Add(tap);
            AccountDevices.Children.Add(icon);
        }
        AccountDevices.IsVisible = AccountDevices.Children.Count > 0;
    }

    private void OnAvatarChanged(object? sender, EventArgs e) => MainThread.BeginInvokeOnMainThread(RefreshAvatar);

    private void RefreshAvatar()
    {
        var path = Services.MobileServices.Instance?.Ibox.PhotoPath;
        AccountPhoto.Source = path is null ? null : ImageSource.FromFile(path);
        AccountPhoto.IsVisible = path is not null;
    }

    private async void OnAccountTapped(object? sender, TappedEventArgs e)
    {
        if (Services.MobileServices.Instance is { } s) { await Shell.Current.Navigation.PushAsync(new Pages.IboxAccountPage(s)); }
    }

    private async void OnPowerTapped(object? sender, EventArgs e)
    {
        try
        {
            if (!_vm.IsConnected && !_vm.IsBusy) { Globe.SetState(PowerVisual.Busy, null); }
            await _vm.ToggleCommand.ExecuteAsync(null);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _vm.ReportUnexpected(ex);
        }
        finally { Globe.SetState(_vm.PowerVisual, _vm.IsConnected ? _vm.CountryCode : null); }
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(HomeViewModel.CountryCode) or nameof(HomeViewModel.IsConnected):
                Globe.SetState(_vm.PowerVisual,_vm.IsConnected?_vm.CountryCode:null); break;
            case nameof(HomeViewModel.IsBusy) or nameof(HomeViewModel.SelectedCountry): RenderCountries(); break;
            case nameof(HomeViewModel.PowerVisual) or nameof(HomeViewModel.AccentGradient):
                Apply(animate: true);
                break;
            case nameof(HomeViewModel.HasActivity):
                if (_vm.HasActivity && !_hadActivity && !Motion.Reduced)
                {
                    ActivityTag.Scale = 0.5;
                    ActivityTag.Opacity = 0;
                    _ = ActivityTag.FadeToAsync(1, 200);
                    _ = ActivityTag.ScaleToAsync(1, 620, Motion.Spring);
                }

                _hadActivity = _vm.HasActivity;
                break;
            case nameof(HomeViewModel.HasError):
                if (_vm.HasError && !_hadError && !Motion.Reduced)
                {
                    ErrorCard.TranslationY = -12;
                    ErrorCard.Opacity = 0;
                    _ = ErrorCard.FadeToAsync(1, 220);
                    _ = ErrorCard.TranslateToAsync(0, 0, 520, Motion.Spring);
                }

                _hadError = _vm.HasError;
                break;
            case nameof(HomeViewModel.LocationFlag) when _vm.IsConnected && !Motion.Reduced:
                FlagLabel.Scale = 0.3;
                _ = FlagLabel.ScaleToAsync(1, 640, Motion.Spring);
                break;
        }
    }

    private void Apply(bool animate)
    {
        Globe.SetState(_vm.PowerVisual,_vm.IsConnected?_vm.CountryCode:null);
        var look = (_vm.PowerVisual, _vm.AccentGradient);
        if (animate && look == _look)
        {
            return;
        }

        _look = look;
        var accent = _vm.AccentColor;
        Power.SetState(_vm.PowerVisual, _vm.AccentGradient, accent, animate);
        Pages.MainNav.Current?.SetPower(_vm.PowerVisual, _vm.AccentGradient, accent);
        ActivityTag.Stroke = new SolidColorBrush(accent.WithAlpha(0.6f));
        ActivityIcon.Color = accent;
        ActivityLabel.TextColor = accent;
        StatusIcon.Color = Rtl.Res("Primary2");
        StatusIcon.Name=_vm.IsConnected?"check":"shield";

        var connected = _vm.IsConnected;
        if (animate && !Motion.Reduced)
        {
            // Hero text rises into place on every state change.
            foreach (var label in new VisualElement[] { BigText, SubText })
            {
                label.Opacity = 0;
                label.TranslationY = 12;
                _ = label.FadeToAsync(1, 260, Easing.CubicOut);
                _ = label.TranslateToAsync(0, 0, 560, Motion.Spring);
            }

            if (connected && !_wasConnected)
            {
                _ = Motion.StretchAsync(InfoCard);
            }
        }

        _wasConnected = connected;
    }

    private async void OnStatsTapped(object? sender, TappedEventArgs e)
    {
        if (!_vm.IsConnected)
        {
            return;
        }

        _ = Motion.TapAsync(Stats);
        await Sheets.ShowAsync(new SpeedTestSheet(_vm), L.Get("Speed_Title"));
    }

    private async Task ShowServerPickerAsync()
    {
        if (IPlatformApplication.Current?.Services.GetService(typeof(ServersViewModel)) is not ServersViewModel servers)
        {
            return;
        }

        await servers.LoadAsync();
        await Sheets.ShowAsync(new ServerPicker(servers, _vm), L.Get("Servers_Select"));
    }
}

/// <summary>Speed test drawer: three big numbers that count while the test runs.</summary>
public sealed class SpeedTestSheet : ContentView
{
    public SpeedTestSheet(HomeViewModel vm)
    {
        BindingContext = vm;
        Label Big(string path, Color color)
        {
            var l = new Label { FontSize = 30, FontFamily = "OpenSansSemibold", HorizontalOptions = LayoutOptions.Center, TextColor = color };
            l.SetBinding(Label.TextProperty, path);
            return l;
        }

        Label Small(string key) => new Label { FontSize = 12, TextColor = Rtl.Res("Text3"), HorizontalOptions = LayoutOptions.Center }.Also(l => l.SetBinding(Label.TextProperty, new Binding($"[{key}]", source: L.Instance)));
        var grid = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star), new(GridLength.Star)], Margin = new Thickness(0, 8) };
        grid.Add(new VerticalStackLayout { Children = { Big(nameof(HomeViewModel.SpeedDown), Rtl.Res("Teal")), Small("Speed_Down") } }, 0, 0);
        grid.Add(new VerticalStackLayout { Children = { Big(nameof(HomeViewModel.SpeedUp), Rtl.Res("Primary2")), Small("Speed_Up") } }, 1, 0);
        grid.Add(new VerticalStackLayout { Children = { Big(nameof(HomeViewModel.SpeedPing), Rtl.Res("Text")), Small("Speed_Ping") } }, 2, 0);
        var bar = new ProgressBar { Margin = new Thickness(0, 8) };
        bar.SetBinding(ProgressBar.ProgressProperty, nameof(HomeViewModel.SpeedFraction));
        bar.SetBinding(IsVisibleProperty, nameof(HomeViewModel.IsSpeedTesting));
        var phase = new Label { FontSize = 12, TextColor = Rtl.Res("Text2"), HorizontalTextAlignment = TextAlignment.Center };
        phase.SetBinding(Label.TextProperty, nameof(HomeViewModel.SpeedPhase));
        var orb = new OrbView { State = Domain.Visuals.OrbState.Listening, Tint = Rtl.Res("Teal"), WidthRequest = 64, HeightRequest = 64, HorizontalOptions = LayoutOptions.Center };
        orb.SetBinding(IsVisibleProperty, nameof(HomeViewModel.IsSpeedTesting));
        var button = new Button { Style = (Style)Microsoft.Maui.Controls.Application.Current!.Resources["Primary"], Margin = new Thickness(0, 12, 0, 0) };
        button.SetBinding(Button.TextProperty, nameof(HomeViewModel.SpeedButtonText));
        button.SetBinding(Button.CommandProperty, nameof(HomeViewModel.SpeedTestCommand));
        Content = new VerticalStackLayout { Padding = new Thickness(20, 4, 20, 8), Children = { orb, grid, bar, phase, button } };
        Loaded += (_, _) =>
        {
            if (!vm.IsSpeedTesting)
            {
                vm.SpeedTestCommand.Execute(null);
            }
        };
    }
}
