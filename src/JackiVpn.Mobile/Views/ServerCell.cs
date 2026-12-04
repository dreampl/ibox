using System.ComponentModel;
using JackiVpn.Mobile.Controls;
using JackiVpn.Mobile.ViewModels;
using Microsoft.Maui.Controls.Shapes;

namespace JackiVpn.Mobile.Views;

/// <summary>
/// One server row: flag, name, protocol and connect time, signal bars and a star. The selected server is a bright
/// card (as in the reference design); selection and favourites animate.
/// </summary>
public sealed class ServerCell : ContentView
{
    private readonly Border _card;
    private readonly Label _name = new() { FontFamily = "OpenSansSemibold", FontSize = 13, LineBreakMode = LineBreakMode.TailTruncation };
    private readonly Label _sub = new() { FontSize = 12, LineBreakMode = LineBreakMode.TailTruncation };
    private readonly Label _flag = new() { FontSize = 18, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
    private readonly Border _flagBubble;
    private readonly SignalBars _bars = new();
    private readonly Label _latency=new() {FontSize=10,WidthRequest=52,MaxLines=1,HorizontalTextAlignment=TextAlignment.Center,FlowDirection=FlowDirection.LeftToRight};
    private readonly Icon _star = new() { Name = "star", Size = 20 };
    private readonly ActivityIndicator _testing = new() { WidthRequest = 22, HeightRequest = 22, IsVisible = false };
    private bool _applyQueued;
    private readonly NexBadge _badge;
    private readonly Border _officialBadge;
    private global::Android.Views.View? _nativeCard;
    private global::Android.Views.GestureDetector? _holdDetector;
    private long _holdUntil;
    private ServerItem? _item;

    public ServerCell(Func<ServerItem, Task> tapped, Func<ServerItem, Task> more, Func<ServerItem, Task> favorite)
    {
        _flagBubble = new Border { WidthRequest = 32, HeightRequest = 32, StrokeShape = new RoundRectangle { CornerRadius = 16 }, StrokeThickness = 0, Content = _flag };
        _badge = new NexBadge { IsVisible = false };
        _officialBadge = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = 7 },
            StrokeThickness = 0,
            Padding = new Thickness(6, 1),
            BackgroundColor = Rtl.Res("PrimarySoft"),
            VerticalOptions = LayoutOptions.Center,
            IsVisible = false,
            Content = new Label { Text = Localization.L.Get("Badge_Official"), FontSize = 10, TextColor = Rtl.Res("Primary2"), FontFamily = "OpenSansSemibold" },
        };
        var starHit = new Grid { WidthRequest = 44, HeightRequest = 44, Children = { _star } };
        var starTap = new TapGestureRecognizer();
        starTap.Tapped += async (_, _) =>
        {
            if (_item is { } i)
            {
                _ = Motion.StretchAsync(_star);
                await favorite(i);
            }
        };
        starHit.GestureRecognizers.Add(starTap);

        var grid = new Grid
        {
            ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto)],
            ColumnSpacing = 10,
        };
        grid.Add(_flagBubble, 0, 0);

        // Name and badge share the row in a grid (a horizontal stack gives the name unlimited width, so long
        // provider names pushed the bars, star and menu out of the card instead of being shortened).
        var nameRow = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = 6 };
        _name.MaxLines = 1;
        _sub.MaxLines = 1;
        _badge.HorizontalOptions = LayoutOptions.Start;
        nameRow.Add(_name, 0, 0);
        nameRow.Add(_badge, 1, 0);
        nameRow.Add(_officialBadge, 1, 0);
        grid.Add(new VerticalStackLayout
        {
            VerticalOptions = LayoutOptions.Center,
            Spacing = 1,
            Children = { nameRow, _sub },
        }, 1, 0);
        grid.Add(new VerticalStackLayout {WidthRequest=52,Spacing=4,VerticalOptions=LayoutOptions.Center,Children={_latency,new Grid {HorizontalOptions=LayoutOptions.Center,Children={_bars,_testing}}}}, 2, 0);
        grid.Add(starHit, 3, 0);
        _card = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = 18 },
            StrokeThickness = 1,
            Padding = new Thickness(12, 10, 6, 10),
            Margin = new Thickness(0, 0, 0, 8),
            Content = grid,
        };
        Content = _card;

        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) =>
        {
            if (_item is { } i && Environment.TickCount64 >= _holdUntil)
            {
                _ = Motion.TapAsync(_card);
                await tapped(i);
            }
        };
        _card.GestureRecognizers.Add(tap);
        async void Held(object? sender, global::Android.Views.View.LongClickEventArgs e)
        {
            e.Handled = true;
            await OpenMore();
        }
        async Task OpenMore()
        {
            if (_holdUntil == long.MaxValue) { return; }
            _holdUntil = long.MaxValue;
            try { if (_item is { } item) { await more(item); } }
            catch (OperationCanceledException) { }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                await Sheets.ShowAsync(new Label { Text = Security.SecretRedactor.Redact(ex.Message), TextColor = Rtl.Res("Text"), Margin = new Thickness(20) }, Localization.L.IsPersian ? "گزینه‌های سرور" : "Server options");
            }
            finally { _holdUntil = Environment.TickCount64 + 400; }
        }
        void Touch(object? sender, global::Android.Views.View.TouchEventArgs e)
        {
            // MAUI's tap recognizer shares this event; keep its Handled value.
            if (e.Event is { } motion) { _holdDetector?.OnTouchEvent(motion); }
        }
        void DetachHold()
        {
            if (_nativeCard is not null) { _nativeCard.LongClick -= Held; _nativeCard.Touch -= Touch; _nativeCard = null; }
            CancelHold(); _holdDetector?.Dispose(); _holdDetector = null;
        }
        void AttachHold()
        {
            DetachHold();
            _nativeCard = _card.Handler?.PlatformView as global::Android.Views.View;
            if (_nativeCard is not null)
            {
                _holdDetector = new global::Android.Views.GestureDetector(_nativeCard.Context!, new HoldListener(() => _ = OpenMore()));
                _nativeCard.LongClickable = true; _nativeCard.LongClick += Held; _nativeCard.Touch += Touch;
            }
        }
        _card.HandlerChanged += (_, _) => AttachHold();
        _card.HandlerChanging += (_, _) => DetachHold();
        Loaded += (_, _) => AttachHold();
        Unloaded += (_, _) => DetachHold();
        SemanticProperties.SetHint(_card, Localization.L.IsPersian ? "برای گزینه‌های بیشتر نگه دارید" : "Touch and hold for more options");
        HeightRequest = 76;
    }

    protected override void OnBindingContextChanged()
    {
        CancelHold();
        base.OnBindingContextChanged();
        if (_item is not null)
        {
            _item.PropertyChanged -= OnItemChanged;
        }

        _item = BindingContext as ServerItem;
        if (_item is not null)
        {
            _item.PropertyChanged += OnItemChanged;
            Apply(animate: false);
        }
    }

    private void CancelHold()
    {
        if (_holdDetector is null) { return; }
        using var cancel = global::Android.Views.MotionEvent.Obtain(0, 0, global::Android.Views.MotionEventActions.Cancel, 0, 0, 0);
        if (cancel is not null) { _holdDetector.OnTouchEvent(cancel); }
    }
    private sealed class HoldListener(Action held) : global::Android.Views.GestureDetector.SimpleOnGestureListener
    {
        public override bool OnDown(global::Android.Views.MotionEvent? e) => true;
        public override void OnLongPress(global::Android.Views.MotionEvent? e) => held();
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_applyQueued) { return; }
        _applyQueued = true;
        MainThread.BeginInvokeOnMainThread(() =>
        {
            _applyQueued = false;
            Apply(animate: false);
        });
    }

    private void Apply(bool animate)
    {
        if (_item is not { } i)
        {
            return;
        }

        var selected = i.IsSelected;
        _name.Text = i.Name;
        _sub.Text = i.Details.Replace(" · "+i.Group,string.Empty,StringComparison.Ordinal);
        _latency.Text=i.Latency;_latency.TextColor=i.Health.Label==Domain.Health.HealthLabel.Unknown?Rtl.Res("Text2"):i.LatencyColor;
        _flag.Text = i.Flag;
        _bars.Level = i.SignalLevel;
        _testing.IsVisible = i.IsTesting;
        _testing.Color = selected ? Color.FromArgb("#2A3550") : Rtl.Res("Text");
        _testing.IsRunning = i.IsTesting;
        _bars.IsVisible = !i.IsTesting;
        _badge.IsVisible = i.IsNex;
        _officialBadge.IsVisible = i.IsOfficial && !i.IsNex;
        _card.BackgroundColor = selected ? Rtl.Res("PrimarySoft") : Rtl.Res("Surface");
        _card.Stroke = selected ? Rtl.Res("Primary2") : Rtl.Res("Stroke");
        _name.TextColor = Rtl.Res("Text");
        _sub.TextColor = Rtl.Res("Text2");
        _flagBubble.BackgroundColor = Rtl.Res("Surface2");
        _star.Color = i.IsFavorite ? Rtl.Res("Primary2") : Rtl.Res("Text3");
        _star.Fill = i.IsFavorite ? new SolidColorBrush(Rtl.Res("Teal")) : null;
        if (animate && selected && !Motion.Reduced)
        {
            _ = Motion.StretchAsync(_card);
        }
    }
}

/// <summary>Group header: subscription name, server count and an open/close chevron that rotates.</summary>
public sealed class ServerGroupHeader : ContentView
{
    private readonly Icon _chevron = new() { Name = "chevron-down", Size = 18 };
    private readonly Label _name = new() { FontFamily = "OpenSansSemibold", FontSize = 13, LineBreakMode = LineBreakMode.TailTruncation };
    private readonly Label _count = new() { FontSize = 12 };
    private readonly Border _official;
    private readonly NexBadge _nex;

    public ServerGroupHeader(ServersViewModel? servers = null)
    {
        _chevron.Color = Rtl.Res("Text3");
        _name.TextColor = Rtl.Res("Text2");
        _count.TextColor = Rtl.Res("Text3");
        _official = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = 7 },
            StrokeThickness = 0,
            Padding = new Thickness(6, 1),
            BackgroundColor = Rtl.Res("PrimarySoft"),
            VerticalOptions = LayoutOptions.Center,
            Content = new Label { FontSize = 10, TextColor = Rtl.Res("Primary2"), FontFamily = "OpenSansSemibold" }
                .Also(l => l.SetBinding(Label.TextProperty, new Binding("[Badge_Official]", source: Localization.L.Instance))),
        };
        _nex = new NexBadge();
        // The name takes the remaining width and is shortened; badge, count and chevron always stay visible.
        var grid = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Auto)], ColumnSpacing = 8, Padding = new Thickness(4, 14, 4, 8) };
        _name.MaxLines = 1;
        _name.VerticalOptions = LayoutOptions.Center;
        grid.Add(_name, 0, 0);
        grid.Add(_official, 1, 0);
        grid.Add(_nex, 1, 0);
        grid.Add(_count, 2, 0);
        grid.Add(_chevron, 3, 0);
        _count.HorizontalOptions = LayoutOptions.End;
        _count.VerticalOptions = LayoutOptions.Center;
        var header=new VerticalStackLayout { Spacing=0,Children={grid} };
        if(servers is not null)
        {
            var update=new Button { Text=Localization.L.IsPersian?"به‌روزرسانی گروه":"Update group",FontSize=12,MinimumHeightRequest=44,Padding=new Thickness(10,4),Command=servers.RefreshGroupCommand };
            var ping=new Button { Text=Localization.L.IsPersian?"پینگ گروه":"Ping group",FontSize=12,MinimumHeightRequest=44,Padding=new Thickness(10,4),Command=servers.TestGroupCommand };
            update.SetBinding(Button.CommandParameterProperty,new Binding("."));ping.SetBinding(Button.CommandParameterProperty,new Binding("."));
            update.SetBinding(IsVisibleProperty,new Binding(nameof(ServerGroup.SubscriptionId),converter:new HasSubscription()));
            header.Add(new HorizontalStackLayout { Spacing=8,Children={update,ping} });
        }
        Content = header;
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) =>
        {
            if (BindingContext is ServerGroup g)
            {
                g.Toggle();
                _ = _chevron.RotateToAsync(g.IsExpanded ? 0 : (Localization.L.IsPersian ? 90 : -90), Motion.Ms(380), Motion.Spring);
            }
        };
        grid.GestureRecognizers.Add(tap);
    }

    private sealed class HasSubscription : IValueConverter
    {
        public object Convert(object? value,Type targetType,object? parameter,System.Globalization.CultureInfo culture)=>value is string { Length:>0 };
        public object ConvertBack(object? value,Type targetType,object? parameter,System.Globalization.CultureInfo culture)=>throw new NotSupportedException();
    }

    protected override void OnBindingContextChanged()
    {
        base.OnBindingContextChanged();
        if (BindingContext is ServerGroup g)
        {
            _name.Text = g.Name;
            _count.Text = g.CountText;
            _official.IsVisible = g.IsOfficial && !g.IsNex;
            _nex.IsVisible = g.IsNex;
            _chevron.Rotation = g.IsExpanded ? 0 : (Localization.L.IsPersian ? 90 : -90);
        }
    }
}
