using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Muted.Core.Settings;
using Muted.Core.Support;

namespace Muted.App.Services;

internal sealed class HotkeyEventArgs(HotkeyAction action, bool isPressed) : EventArgs
{
    public HotkeyAction Action { get; } = action;

    /// <summary>True on key down, false on key up. Toggle actions only fire on key down.</summary>
    public bool IsPressed { get; } = isPressed;
}

/// <summary>
/// System-wide shortcuts through a low-level keyboard hook. RegisterHotKey cannot see
/// key releases, and push-to-talk needs them, so the hook is the only workable route.
/// Keys are never swallowed: whatever you press still reaches the game or call app.
/// </summary>
internal sealed class GlobalHotkeyService : IDisposable
{
    private const int WhKeyboardLowLevel = 13;
    private const int HcAction = 0;
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;

    private readonly LowLevelKeyboardProc _callback;
    private readonly HotkeyTracker _tracker = new(IsDown);
    private readonly DispatcherTimer _talkKeyTimer;
    private readonly FileLog _log;
    private IntPtr _hook;
    private bool _disposed;

    public GlobalHotkeyService(FileLog log)
    {
        _log = log;
        _callback = OnKeyboardEvent;

        // Only runs while push-to-talk is held, to notice a release Windows never reported.
        _talkKeyTimer = new DispatcherTimer(DispatcherPriority.Input)
        {
            Interval = TimeSpan.FromMilliseconds(50)
        };
        _talkKeyTimer.Tick += (_, _) => Raise(_tracker.CheckTalkKey());
    }

    public event EventHandler<HotkeyEventArgs>? Triggered;

    /// <summary>True when the hook is installed, which only happens if a key is assigned.</summary>
    public bool IsActive => _hook != IntPtr.Zero;

    public void Update(IReadOnlyList<HotkeyBinding> bindings)
    {
        if (_disposed)
        {
            return;
        }

        Raise(_tracker.SetBindings(bindings));
        if (!_tracker.HasBindings)
        {
            Uninstall();
            return;
        }

        Install();
    }

    private void Install()
    {
        if (_hook != IntPtr.Zero)
        {
            return;
        }

        try
        {
            using var process = Process.GetCurrentProcess();
            using var module = process.MainModule;
            var moduleHandle = module is null ? IntPtr.Zero : GetModuleHandle(module.ModuleName);
            _hook = SetWindowsHookEx(WhKeyboardLowLevel, _callback, moduleHandle, 0);
            if (_hook == IntPtr.Zero)
            {
                _log.WriteMessage(
                    $"Global shortcuts could not be installed (error {Marshal.GetLastWin32Error()}).");
            }
        }
        catch (Exception exception)
        {
            _log.Write(exception, "Install global shortcuts");
        }
    }

    private void Uninstall()
    {
        if (_hook == IntPtr.Zero)
        {
            return;
        }

        UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
    }

    private IntPtr OnKeyboardEvent(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code != HcAction)
        {
            return CallNextHookEx(_hook, code, wParam, lParam);
        }

        try
        {
            var message = (int)wParam;
            var isDown = message is WmKeyDown or WmSysKeyDown;
            var isUp = message is WmKeyUp or WmSysKeyUp;
            if (isDown || isUp)
            {
                var data = Marshal.PtrToStructure<KeyboardHookStruct>(lParam);
                Raise(_tracker.KeyChanged((int)data.VirtualKeyCode, isDown));
            }
        }
        catch (Exception exception)
        {
            _log.Write(exception, "Handle global shortcut");
        }

        // Never returning 1 keeps the key working in whatever app has focus.
        return CallNextHookEx(_hook, code, wParam, lParam);
    }

    private void Raise(IReadOnlyList<HotkeyChange> changes)
    {
        _talkKeyTimer.IsEnabled = _tracker.IsTalkKeyHeld;
        foreach (var change in changes)
        {
            Triggered?.Invoke(this, new HotkeyEventArgs(change.Action, change.IsPressed));
        }
    }

    private static bool IsDown(int virtualKey) => (GetAsyncKeyState(virtualKey) & 0x8000) != 0;

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _talkKeyTimer.Stop();
        Uninstall();
    }

    private delegate IntPtr LowLevelKeyboardProc(int code, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardHookStruct
    {
        public uint VirtualKeyCode;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(
        int hookId,
        LowLevelKeyboardProc callback,
        IntPtr moduleHandle,
        uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? moduleName);
}
