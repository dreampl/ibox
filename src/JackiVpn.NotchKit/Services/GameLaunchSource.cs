using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace JackiVpn.Desktop.Services;

public sealed class GameLaunchSource : IDisposable
{
    private readonly Action<string> _show;
    private readonly Dispatcher _ui = Dispatcher.CurrentDispatcher;
    private readonly HashSet<int> _seen = [];
    private readonly EventProc _callback;
    private readonly nint _hook;
    public GameLaunchSource(Action<string> show)
    {
        _show = show;
        _callback = (_, _, window, _, _, _, _) => _ui.BeginInvoke(() => Inspect(window));
        _hook = SetWinEventHook(3, 3, 0, _callback, 0, 0, 2);
    }
    private void Inspect(nint window)
    {
        try
        {
            GetWindowThreadProcessId(window, out var pid);
            if (pid == 0 || _seen.Contains((int)pid)) { return; }
            using var process = Process.GetProcessById((int)pid);
            var path = process.MainModule?.FileName;
            if (path is null || !(path.Contains(@"\steamapps\common\", StringComparison.OrdinalIgnoreCase) || path.Contains(@"\epic games\", StringComparison.OrdinalIgnoreCase) || JackiVpn.Domain.Usage.TrafficCatalog.IsGame(path))) { return; }
            if (_seen.Count >= 128) { _seen.Clear(); } _seen.Add((int)pid);
            var name = process.MainWindowTitle;
            _show(string.IsNullOrWhiteSpace(name) ? Path.GetFileNameWithoutExtension(path) : name[..Math.Min(name.Length, 90)]);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or ArgumentException) { }
    }
    public void Dispose() { if (_hook != 0) { UnhookWinEvent(_hook); } }
    private delegate void EventProc(nint hook, uint evt, nint window, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] private static extern nint SetWinEventHook(uint min, uint max, nint module, EventProc callback, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool UnhookWinEvent(nint hook);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint process);
}
