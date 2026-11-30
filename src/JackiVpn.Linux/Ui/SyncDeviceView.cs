using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using JackiVpn.Application.Ecosystem;
using static JackiVpn.Linux.Ui.Ui;

namespace JackiVpn.Linux.Ui;

internal sealed class SyncDeviceView : StackPanel, IEcosystemPrompt
{
    private readonly Shell _shell;
    private readonly EcosystemService _service;
    private readonly TextBlock _status = T("Open Sync device on your phone, on the same local network.");
    private readonly StackPanel _peers = new() { Spacing = 8 };
    public SyncDeviceView(Shell shell)
    {
        _shell = shell; Spacing = 14;
        var s = shell.Services;
        var id = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("eco|" + s.Settings.Current.Device.Hwid)))[..24];
        _service = new EcosystemService(s.SubscriptionService, s.Subscriptions, this, () => Environment.MachineName, "Linux", id, s.Logger);
        Children.Add(_status); Children.Add(Primary("Find devices", async () =>
        {
            _peers.Children.Clear(); _status.Text = "Looking on your local network…";
            try
            {
                var peers = await _service.ScanAsync(null, shell.Lifetime.Token);
                foreach (var peer in peers) { _peers.Children.Add(Ghost("Send subscriptions to " + peer.Name, async () =>
                {
                    try
                    {
                        var subs = await s.Subscriptions.GetAllAsync(shell.Lifetime.Token);
                        var result = await _service.SendAsync(peer, subs.Select(x => x.Id).ToArray(), code => Dispatcher.UIThread.Post(() => _status.Text = "Compare this code on the phone: " + code), shell.Lifetime.Token);
                        _status.Text = result.Accepted ? $"{result.Imported} subscriptions transferred." : "Transfer was not accepted.";
                    }
                    catch (Exception ex) when (ex is not OutOfMemoryException) { _status.Text = Security.SecretRedactor.Redact(ex.Message); }
                })); }
                _status.Text = peers.Count == 0 ? "No devices found. You can also send from your phone to this device." : "Choose a device, or send from your phone.";
            }
            catch (Exception ex) when (ex is not OutOfMemoryException) { _status.Text = Security.SecretRedactor.Redact(ex.Message); }
        })); Children.Add(_peers);
        AttachedToVisualTree += (_, _) => { if (!_service.Start()) { _status.Text = "The sync port is in use. Close another IBOX sync window and try again."; } };
        DetachedFromVisualTree += async (_, _) => await _service.DisposeAsync();
    }
    public async Task<bool> ConfirmIncomingAsync(IncomingOffer offer, CancellationToken ct)
    {
        var result = await Dispatcher.UIThread.InvokeAsync(() => _shell.ConfirmAsync("Receive subscriptions", $"{offer.FromName} · {offer.Code}\nCompare this code on both devices before accepting.", "Receive"));
        ct.ThrowIfCancellationRequested(); return result;
    }
}
