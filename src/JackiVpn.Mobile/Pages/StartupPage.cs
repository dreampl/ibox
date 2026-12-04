using Microsoft.Extensions.Logging;
using JackiVpn.Mobile.Controls;
using JackiVpn.Mobile.Localization;
using JackiVpn.Mobile.Services;

namespace JackiVpn.Mobile.Pages;

public sealed class StartupPage : ContentPage
{
    private readonly MobileServices _services;
    private bool _started;
    public StartupPage(MobileServices services)
    {
        _services=services;
        Shell.SetNavBarIsVisible(this,false);
        SetDynamicResource(BackgroundColorProperty,"Bg");
        Content=new Label {Text="IBOX",FontFamily="OpenSansSemibold",FontSize=28,HorizontalOptions=LayoutOptions.Center,VerticalOptions=LayoutOptions.Center};
        Loaded+=async(_,_)=>await StartAsync();
    }
    private async Task StartAsync()
    {
        if(_started)return;_started=true;
        try
        {
            await _services.InitializeSettingsAsync();
            Motion.Configure(_services.Settings.Current.Ui);
            Appearance.Apply(_services.Settings.Current.Ui.Theme);
            L.Instance.Apply(_services.Settings.Current.Ui.Language);
            _ = _services.Privacy.StartAsync(_services.Lifetime);
            if(!_services.Settings.Current.Ui.OnboardingDone)
            {
                var tour=new OnboardingPage(_services,ShowMainAsync);
                await Navigation.PushModalAsync(tour,false);
                // Local preparation starts only after the tour owns the visible window.
                _ = InitializeInBackgroundAsync();
            }
            else await ShowMainAsync(false);
        }
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {
            _started=false;
            var retry=new Button {Text=L.IsPersian?"تلاش دوباره":"Try again",HorizontalOptions=LayoutOptions.Center,VerticalOptions=LayoutOptions.Center};
            retry.Clicked+=async(_,_)=>await StartAsync();Content=retry;
            _services.Logger.LogWarning("Startup preparation failed: {Kind}",ex.GetType().Name);
        }
    }
    private async Task InitializeInBackgroundAsync()
    {
        try {await Task.Run(()=>_services.InitializeAsync());}
        catch(Exception ex) when(ex is not OutOfMemoryException) {_services.Logger.LogWarning("Deferred preparation failed: {Kind}",ex.GetType().Name);}
    }
    private async Task ShowMainAsync(bool choose)
    {
        await _services.InitializeAsync();
        await _services.Settings.FlushAsync();
        if(Shell.Current is AppShell shell) {shell.ActivateMain();if(!Navigation.ModalStack.OfType<OnboardingPage>().Any())await shell.AnimateMainAsync();}
        if(choose) MainNav.Current?.Select(1,raise:true);
    }
}
