using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using JackiVpn.Desktop.Services;

namespace JackiVpn.Desktop.Views;

public sealed class PhoneLinkView : StackPanel
{
    public PhoneLinkView(BluetoothPhoneSource source, bool enabled, Action<bool> saveEnabled, Action<string?> saveDevice)
    {
        var toggle = new CheckBox { Content = "Receive phone notifications (optional)", IsChecked = enabled, MinHeight = 40 };
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,8,0,8), Text = "Android: enable sharing in IBOX on the phone and receiving in IBOX on this computer. iPhone: pair in system Bluetooth settings, then select it below and allow Share System Notifications." };
        var devices = new ListBox { MinHeight = 208, MaxHeight = 260, DisplayMemberPath = "Name", SelectedValuePath = "Id" };
        var scan = new Button { Content = "List paired Bluetooth phones", MinHeight = 36, Margin = new Thickness(0,8,0,8) };
        var connect = new Button { Content = "Connect iPhone over Bluetooth", MinHeight = 36 };
        var stop = new Button { Content = "Disconnect Bluetooth phone", MinHeight = 36, Margin = new Thickness(0,8,0,0) };
        toggle.Click += (_, _) => { var on = toggle.IsChecked == true; saveEnabled(on); if (!on) { source.Disconnect(); saveDevice(null); status.Text = "Phone notifications off."; } };
        scan.Click += async (_, _) =>
        {
            scan.IsEnabled = false;
            try { var list = await BluetoothPhoneSource.PairedAsync(); devices.ItemsSource = System.Linq.Enumerable.Select(list, d => new Device(d.Id,d.Name)); status.Text = list.Count == 0 ? "No paired Bluetooth LE devices. Pair your iPhone in system settings first." : "Select your iPhone. Other devices may not expose ANCS."; }
            catch (Exception ex) when (ex is not OutOfMemoryException) { status.Text = ex.Message; }
            finally { scan.IsEnabled = true; }
        };
        connect.Click += async (_, _) =>
        {
            if (toggle.IsChecked != true) { status.Text = "Enable phone notifications first."; return; }
            if (devices.SelectedItem is not Device device) { status.Text = "Choose a paired phone first."; return; }
            connect.IsEnabled = false;
            try { await source.ConnectAsync(device.Id); saveDevice(device.Id); }
            catch (Exception ex) when (ex is not OutOfMemoryException) { status.Text = ex.Message; }
            finally { connect.IsEnabled = true; }
        };
        stop.Click += (_, _) => { source.Disconnect(); saveDevice(null); status.Text = "Bluetooth phone disconnected."; };
        Action<string> changed = text => Dispatcher.BeginInvoke(() => status.Text = text);
        Action<int> battery = level => Dispatcher.BeginInvoke(() => status.Text = $"Phone battery: {level}%");
        Loaded += (_, _) => { source.Status += changed; source.Battery += battery; scan.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); };
        Unloaded += (_, _) => { source.Status -= changed; source.Battery -= battery; };
        var contents = new CheckBox { Content = "Include message previews from iPhone", IsChecked = source.IncludeText, MinHeight = 40 };
        contents.Click += (_,_) => source.IncludeText = contents.IsChecked == true;
        Children.Add(contents); Children.Add(toggle); Children.Add(status); Children.Add(scan); Children.Add(devices); Children.Add(connect); Children.Add(stop);
    }
    private sealed record Device(string Id, string Name);
}
