using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using System.Text.Json.Nodes;
using static JackiVpn.Linux.Ui.Ui;

namespace JackiVpn.Linux.Ui;

internal sealed class PhoneSettingsView : StackPanel
{
    public PhoneSettingsView(Shell shell)
    {
        Spacing = 14;
        var enabled = new CheckBox { Content = "Receive iPhone notifications over Bluetooth" };
        var status = Hint("Pair and trust iPhone in Linux Bluetooth settings. On iPhone, allow Share System Notifications. This feature uses ANCS; availability depends on the pairing and Bluetooth adapter. Battery is shown only when exposed by the phone. Optional dependency: python3-bleak.");
        var phones = new List<Device>();
        var list = new ListBox { HorizontalAlignment = HorizontalAlignment.Stretch, MinHeight = 208, MaxHeight = 260 };
        enabled.IsCheckedChanged += (_, _) => { if (enabled.IsChecked != true) { shell.PhoneBluetooth.Dispose(); status.Text = "Phone notifications off."; } };
        var contents = new CheckBox { Content="Include message previews from iPhone" }; Children.Add(contents);
        Children.Add(enabled); Children.Add(status);
        Children.Add(Ghost("List paired phones", () => { phones.Clear(); list.ItemsSource = null; try { shell.PhoneBluetooth.Start(null); } catch (Exception ex) when (ex is not OutOfMemoryException) { status.Text = ex.Message; } }));
        Children.Add(list);
        Children.Add(Primary("Connect iPhone", () =>
        {
            if (enabled.IsChecked != true || list.SelectedItem is not Device phone) { status.Text = "Enable receiving and select a paired iPhone first."; return; }
            try { shell.PhoneBluetooth.Start(phone.Id,contents.IsChecked==true); status.Text = "Connecting…"; }
            catch (Exception ex) when (ex is not OutOfMemoryException) { status.Text = ex.Message; }
        }));
        Children.Add(Ghost("Disconnect", () => { shell.PhoneBluetooth.Dispose(); status.Text = "Phone disconnected."; }));
        Action<JsonObject> received = data => Dispatcher.UIThread.Post(() =>
        {
            switch (data["kind"]?.ToString())
            {
                case "device": phones.Add(new(data["id"]!.ToString(), data["name"]!.ToString())); list.ItemsSource = phones.ToArray(); break;
                case "status": status.Text = data["text"]?.ToString(); break;
                case "battery": status.Text = "Phone battery: " + data["level"] + "%"; break;
            }
        });
        AttachedToVisualTree += (_, _) => { shell.PhoneBluetooth.Received += received; try { shell.PhoneBluetooth.Start(null); } catch(Exception ex) when(ex is not OutOfMemoryException) { status.Text=ex.Message; } };
        DetachedFromVisualTree += (_, _) => shell.PhoneBluetooth.Received -= received;
    }
    private sealed record Device(string Id, string Name) { public override string ToString() => Name; }
}
