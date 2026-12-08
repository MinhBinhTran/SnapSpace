using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace SnapSpace.App.Runtime;

/// <summary>
/// Minimal hidden top-level native message host that receives global hotkeys and
/// Windows display/power/theme broadcast messages even when no WPF shell window exists.
/// </summary>
internal sealed class NativeRuntimeHost : IDisposable
{
    private const int WsPopup = unchecked((int)0x80000000);
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;

    private const int WmSettingChange = 0x001A;
    private const int WmDisplayChange = 0x007E;
    private const int WmPowerBroadcast = 0x0218;
    private const int WmDeviceChange = 0x0219;
    private const int WmDpiChanged = 0x02E0;
    private const int WmHotkey = 0x0312;

    private const int SpiSetWorkArea = 0x002F;
    private const int PbtApmResumeSuspend = 0x0007;
    private const int PbtApmResumeAutomatic = 0x0012;
    private const int PbtPowerSettingChange = 0x8013;
    private const int DbtDevNodesChanged = 0x0007;

    private static readonly Guid GuidLidSwitchStateChange = new("BA3E0F4D-B817-4094-A2D1-D56379E6A0F3");
    private static readonly Guid GuidConsoleDisplayState = new("6FE69556-704A-47A0-8F24-C28D936FDA47");

    private readonly HwndSource hwndSource;
    private IntPtr lidPowerNotifyHandle;
    private IntPtr displayPowerNotifyHandle;
    private bool disposed;

    public NativeRuntimeHost()
    {
        var parameters = new HwndSourceParameters("SnapSpaceRuntimeHost")
        {
            Width = 0,
            Height = 0,
            PositionX = 0,
            PositionY = 0,
            WindowStyle = WsPopup,
            ExtendedWindowStyle = WsExToolWindow | WsExNoActivate
        };

        hwndSource = new HwndSource(parameters);
        hwndSource.AddHook(WndProc);
        RegisterDisplayPowerNotifications(hwndSource.Handle);
    }

    public IntPtr Handle => hwndSource.Handle;

    public Func<int, bool>? HotkeyMessageHandler { get; set; }
    public event Action<string>? DisplayEnvironmentSignalReceived;
    public event Action? SystemThemeSignalReceived;

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (disposed)
            return IntPtr.Zero;

        if (msg == WmHotkey)
        {
            if (HotkeyMessageHandler?.Invoke(wParam.ToInt32()) == true)
            {
                handled = true;
                return IntPtr.Zero;
            }
        }
        else if (msg == WmSettingChange)
        {
            SystemThemeSignalReceived?.Invoke();
            if (wParam.ToInt32() == SpiSetWorkArea)
                DisplayEnvironmentSignalReceived?.Invoke("WorkAreaChanged");
        }
        else if (msg == WmDisplayChange)
        {
            DisplayEnvironmentSignalReceived?.Invoke("WM_DISPLAYCHANGE");
        }
        else if (msg == WmDpiChanged)
        {
            DisplayEnvironmentSignalReceived?.Invoke("WM_DPICHANGED");
        }
        else if (msg == WmPowerBroadcast)
        {
            int pbt = wParam.ToInt32();
            if (pbt is PbtApmResumeAutomatic or PbtApmResumeSuspend or PbtPowerSettingChange)
                DisplayEnvironmentSignalReceived?.Invoke("WM_POWERBROADCAST");
        }
        else if (msg == WmDeviceChange && wParam.ToInt32() == DbtDevNodesChanged)
        {
            DisplayEnvironmentSignalReceived?.Invoke("WM_DEVICECHANGE");
        }

        return IntPtr.Zero;
    }

    private void RegisterDisplayPowerNotifications(IntPtr handle)
    {
        if (handle == IntPtr.Zero)
            return;

        Guid lidGuid = GuidLidSwitchStateChange;
        Guid dispGuid = GuidConsoleDisplayState;
        lidPowerNotifyHandle = RegisterPowerSettingNotification(handle, ref lidGuid, 0);
        displayPowerNotifyHandle = RegisterPowerSettingNotification(handle, ref dispGuid, 0);
    }

    private void UnregisterDisplayPowerNotifications()
    {
        if (lidPowerNotifyHandle != IntPtr.Zero)
        {
            _ = UnregisterPowerSettingNotification(lidPowerNotifyHandle);
            lidPowerNotifyHandle = IntPtr.Zero;
        }

        if (displayPowerNotifyHandle != IntPtr.Zero)
        {
            _ = UnregisterPowerSettingNotification(displayPowerNotifyHandle);
            displayPowerNotifyHandle = IntPtr.Zero;
        }
    }

    public void Dispose()
    {
        if (disposed)
            return;

        disposed = true;
        UnregisterDisplayPowerNotifications();
        if (!hwndSource.IsDisposed)
        {
            hwndSource.RemoveHook(WndProc);
            hwndSource.Dispose();
        }
    }

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern IntPtr RegisterPowerSettingNotification(IntPtr hRecipient, ref Guid powerSettingGuid, uint flags);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterPowerSettingNotification(IntPtr handle);
}
