using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using JackiVpn.Domain.Bar;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using Windows.Storage.Streams;

namespace JackiVpn.Desktop.Services;

public sealed class BluetoothPhoneSource : IDisposable
{
    private BluetoothLEDevice? _device;
    private readonly List<GattDeviceService> _services = [];
    private GattCharacteristic? _source, _control, _data, _battery;
    private readonly SemaphoreSlim _requests = new(1,1);
    private readonly List<byte> _buffer = [];
    private readonly object _responseGate = new();
    private TaskCompletionSource<PhoneNotice>? _pending;
    private uint _uid;
    private int _generation, _queued, _connecting;
    private string _name = "iPhone";
    public bool IncludeText { get; set; }
    public string DeviceName => _name;
    public event Action<PhoneNotice>? Notice;
    public event Action<int>? Battery;
    public event Action<string>? Status;
    private static readonly string RecentPath = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IBOX", "phone-recent.json");
    private static List<string> Recent()
    {
        try { return System.Text.Json.JsonSerializer.Deserialize<List<string>>(System.IO.File.ReadAllText(RecentPath))??[]; }
        catch(Exception ex) when(ex is System.IO.IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { return []; }
    }
    public static async Task<IReadOnlyList<(string Id, string Name)>> PairedAsync()
    {
        var recent=Recent();
        return (await DeviceInformation.FindAllAsync(BluetoothLEDevice.GetDeviceSelectorFromPairingState(true))).OrderBy(d=>recent.IndexOf(d.Id) is var i && i>=0?i:int.MaxValue).Select(d=>(d.Id,d.Name)).ToArray();
    }
    public async Task ConnectAsync(string id)
    {
        if (Interlocked.Exchange(ref _connecting, 1) != 0) { throw new InvalidOperationException("A Bluetooth connection is already in progress. Wait, then retry."); }
        Disconnect(); var generation = _generation;
        try
        {
            Status?.Invoke("Connecting to the paired phone…");
            var device = await BluetoothLEDevice.FromIdAsync(id) ?? throw new InvalidOperationException("Bluetooth device unavailable. Pair it in Windows Settings first.");
            if (generation != _generation) { device.Dispose(); return; } _device = device; _name = device.Name;
            device.ConnectionStatusChanged += OnConnection;
            var result = await device.GetGattServicesForUuidAsync(Guid.Parse(AncsProtocol.Service), BluetoothCacheMode.Uncached);
            if (generation != _generation) { foreach (var service in result.Services) { service.Dispose(); } return; }
            if (result.Status != GattCommunicationStatus.Success || result.Services.Count == 0) { throw new InvalidOperationException("ANCS is unavailable. Unlock iPhone, enable Share System Notifications for this paired computer, then retry. This Bluetooth adapter or pairing may not expose ANCS."); }
            _services.AddRange(result.Services); var ancs = result.Services[0];
            _source = await Characteristic(ancs, AncsProtocol.Source); _control = await Characteristic(ancs, AncsProtocol.Control); _data = await Characteristic(ancs, AncsProtocol.Data);
            if (generation != _generation) { return; }
            if (_source is null) { throw new InvalidOperationException("The phone did not expose a notification source."); }
            if (_data is not null) { _data.ValueChanged += OnData; await Subscribe(_data); }
            _source.ValueChanged += OnSource; await Subscribe(_source);
            var batteries = await device.GetGattServicesForUuidAsync(GattServiceUuids.Battery);
            _services.AddRange(batteries.Services);
            if (batteries.Services.FirstOrDefault() is { } batteryService)
            {
                _battery = await Characteristic(batteryService, GattCharacteristicUuids.BatteryLevel.ToString());
                if (_battery is not null)
                {
                    var level = await _battery.ReadValueAsync(); if (level.Status == GattCommunicationStatus.Success) { ReadBattery(level.Value); }
                    if ((_battery.CharacteristicProperties & GattCharacteristicProperties.Notify) != 0) { _battery.ValueChanged += OnBattery; await Subscribe(_battery); }
                }
            }
            try { var recent=Recent(); recent.Remove(id); recent.Insert(0,id); System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(RecentPath)!); System.IO.File.WriteAllText(RecentPath,System.Text.Json.JsonSerializer.Serialize(recent.Take(16))); } catch(Exception ex) when(ex is System.IO.IOException or UnauthorizedAccessException) { }
            Status?.Invoke("Connected to " + _name + ". Battery appears only if the phone exposes it.");
        }
        catch { if (generation == _generation) { Disconnect(); } throw; }
        finally { Volatile.Write(ref _connecting, 0); }
    }
    private static async Task<GattCharacteristic?> Characteristic(GattDeviceService service, string uuid)
    {
        var result = await service.GetCharacteristicsForUuidAsync(Guid.Parse(uuid)); return result.Status == GattCommunicationStatus.Success ? result.Characteristics.FirstOrDefault() : null;
    }
    private static async Task Subscribe(GattCharacteristic c)
    {
        if (await c.WriteClientCharacteristicConfigurationDescriptorAsync(GattClientCharacteristicConfigurationDescriptorValue.Notify) != GattCommunicationStatus.Success) { throw new InvalidOperationException("The phone denied notification access. Approve sharing on iPhone and retry."); }
    }
    private static byte[] Bytes(Windows.Storage.Streams.IBuffer value) { using var reader = DataReader.FromBuffer(value); var bytes = new byte[value.Length]; reader.ReadBytes(bytes); return bytes; }
    private void OnSource(GattCharacteristic sender, GattValueChangedEventArgs args)
    {
        var bytes = Bytes(args.CharacteristicValue);
        if (bytes.Length != 8 || bytes[0] > 1 || (bytes[1] & 4) != 0) { return; }
        var uid = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4));
        if (_control is null || _data is null) { Notice?.Invoke(new(uid.ToString(), "iPhone", "New notification", null, DateTimeOffset.UtcNow)); return; }
        if (Interlocked.Increment(ref _queued) > 12) { Interlocked.Decrement(ref _queued); return; }
        _ = FetchAsync(uid, _generation);
    }
    private async Task FetchAsync(uint uid, int generation)
    {
        await _requests.WaitAsync();
        try
        {
            if (generation != _generation || _control is null) { return; }
            var pending = new TaskCompletionSource<PhoneNotice>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_responseGate) { _uid = uid; _buffer.Clear(); _pending = pending; }
            using var writer = new DataWriter(); writer.WriteBytes(AncsProtocol.Request(uid));
            if (await _control.WriteValueAsync(writer.DetachBuffer(), GattWriteOption.WriteWithResponse) != GattCommunicationStatus.Success) { return; }
            var notice = await pending.Task.WaitAsync(TimeSpan.FromSeconds(6)); if (generation == _generation) { Notice?.Invoke(notice with { Text = IncludeText ? notice.Text : null }); }
        }
        catch (Exception ex) when (ex is TimeoutException or OperationCanceledException or System.Runtime.InteropServices.COMException or InvalidOperationException or ObjectDisposedException) { Status?.Invoke("Notification details unavailable. Check iPhone sharing permission."); }
        finally { lock (_responseGate) { _pending = null; } _requests.Release(); Interlocked.Decrement(ref _queued); }
    }
    private void OnData(GattCharacteristic sender, GattValueChangedEventArgs args)
    {
        lock (_responseGate)
        {
            if (_pending is null || !ReferenceEquals(sender, _data)) { return; } _buffer.AddRange(Bytes(args.CharacteristicValue));
            if (_buffer.Count > 8192) { _pending.TrySetCanceled(); return; }
            if (AncsProtocol.TryRead(_buffer.ToArray(), _uid, out var notice)) { _pending.TrySetResult(notice!); }
        }
    }
    private void ReadBattery(Windows.Storage.Streams.IBuffer value) { var bytes = Bytes(value); if (bytes.Length > 0 && bytes[0] <= 100) { Battery?.Invoke(bytes[0]); } }
    private void OnBattery(GattCharacteristic sender, GattValueChangedEventArgs args) => ReadBattery(args.CharacteristicValue);
    private void OnConnection(BluetoothLEDevice device, object args) { if (device.ConnectionStatus == BluetoothConnectionStatus.Disconnected) { Battery?.Invoke(-1); Status?.Invoke("Phone disconnected. Reconnect from Phone settings."); } }
    public void Disconnect()
    {
        _generation++; lock (_responseGate) { _pending?.TrySetCanceled(); }
        Battery?.Invoke(-1);
        if (_source is not null) { _source.ValueChanged -= OnSource; } if (_data is not null) { _data.ValueChanged -= OnData; } if (_battery is not null) { _battery.ValueChanged -= OnBattery; }
        _source = _control = _data = _battery = null;
        foreach (var service in _services) { service.Dispose(); } _services.Clear();
        if (_device is not null) { _device.ConnectionStatusChanged -= OnConnection; _device.Dispose(); _device = null; }
    }
    public void Dispose() => Disconnect();
}
