using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace SnapSpace.App.SystemTray;

internal sealed class TrayIconService : IDisposable
{
    private const int WmTrayCallback = 0x0400 + 201;
    private const int WmLButtonDblClk = 0x0203;
    private const int WmRButtonUp = 0x0205;
    private const int WmContextMenu = 0x007B;

    private const uint NimAdd = 0x00000000;
    private const uint NimModify = 0x00000001;
    private const uint NimDelete = 0x00000002;
    private const uint NifMessage = 0x00000001;
    private const uint NifIcon = 0x00000002;
    private const uint NifTip = 0x00000004;
    private const uint NifInfo = 0x00000010;
    private const uint NiifInfo = 0x00000001;

    private const uint MfString = 0x00000000;
    private const uint MfSeparator = 0x00000800;
    private const uint MfGrayed = 0x00000001;
    private const uint TpmReturnCmd = 0x0100;
    private const uint TpmRightButton = 0x0002;

    private const int CmdOpen = 1;
    private const int CmdQuickLayout = 2;
    private const int CmdUndo = 3;
    private const int CmdSettings = 4;
    private const int CmdExit = 5;

    private readonly Func<bool> canUndoProvider;
    private readonly HwndSource messageWindow;
    private readonly IntPtr hIcon;
    private bool added;
    private bool disposed;

    public TrayIconService(Func<bool> canUndoProvider)
    {
        this.canUndoProvider = canUndoProvider ?? throw new ArgumentNullException(nameof(canUndoProvider));

        var parameters = new HwndSourceParameters("SnapSpaceTrayMessageWindow")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0
        };
        messageWindow = new HwndSource(parameters);
        messageWindow.AddHook(WndProc);

        hIcon = CreateSnapSpaceIcon();
        AddTrayIcon();
    }

    public event EventHandler? OpenRequested;
    public event EventHandler? QuickLayoutRequested;
    public event EventHandler? UndoRequested;
    public event EventHandler? SettingsRequested;
    public event EventHandler? ExitRequested;

    public void ShowBalloon(string title, string message)
    {
        if (disposed || !added)
            return;

        var data = CreateBaseData();
        data.Flags = NifInfo;
        data.InfoTitle = title;
        data.Info = message;
        data.InfoFlags = NiifInfo;
        _ = Shell_NotifyIconW(NimModify, ref data);
    }

    public void Dispose()
    {
        if (disposed)
            return;

        disposed = true;
        if (added)
        {
            var data = CreateBaseData();
            _ = Shell_NotifyIconW(NimDelete, ref data);
            added = false;
        }

        if (hIcon != IntPtr.Zero)
            _ = DestroyIcon(hIcon);

        messageWindow.RemoveHook(WndProc);
        messageWindow.Dispose();
    }

    private void AddTrayIcon()
    {
        var data = CreateBaseData();
        data.Flags = NifMessage | NifIcon | NifTip;
        data.CallbackMessage = WmTrayCallback;
        data.Icon = hIcon;
        data.Tip = "SnapSpace — Sắp xếp cửa sổ";
        added = Shell_NotifyIconW(NimAdd, ref data);
    }

    private NOTIFYICONDATAW CreateBaseData() =>
        new()
        {
            Size = (uint)Marshal.SizeOf<NOTIFYICONDATAW>(),
            Hwnd = messageWindow.Handle,
            Id = 1,
            Tip = string.Empty,
            Info = string.Empty,
            InfoTitle = string.Empty
        };

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmTrayCallback && !disposed)
        {
            int mouseMsg = lParam.ToInt32() & 0xFFFF;
            if (mouseMsg == WmLButtonDblClk)
            {
                OpenRequested?.Invoke(this, EventArgs.Empty);
                handled = true;
            }
            else if (mouseMsg is WmRButtonUp or WmContextMenu)
            {
                ShowContextMenu();
                handled = true;
            }
        }

        return IntPtr.Zero;
    }

    private void ShowContextMenu()
    {
        IntPtr hMenu = CreatePopupMenu();
        if (hMenu == IntPtr.Zero)
            return;

        try
        {
            AppendMenuW(hMenu, MfString, CmdOpen, "Mở SnapSpace");
            AppendMenuW(hMenu, MfString, CmdQuickLayout, "Quick Layout");
            AppendMenuW(hMenu, MfString | (canUndoProvider() ? 0u : MfGrayed), CmdUndo, "Hoàn tác");
            AppendMenuW(hMenu, MfString, CmdSettings, "Cài đặt");
            AppendMenuW(hMenu, MfSeparator, 0, string.Empty);
            AppendMenuW(hMenu, MfString, CmdExit, "Thoát");

            GetCursorPos(out POINT pt);
            SetForegroundWindow(messageWindow.Handle);
            uint cmd = TrackPopupMenuEx(hMenu, TpmReturnCmd | TpmRightButton, pt.X, pt.Y, messageWindow.Handle, IntPtr.Zero);

            switch ((int)cmd)
            {
                case CmdOpen:
                    OpenRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case CmdQuickLayout:
                    QuickLayoutRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case CmdUndo:
                    UndoRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case CmdSettings:
                    SettingsRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case CmdExit:
                    ExitRequested?.Invoke(this, EventArgs.Empty);
                    break;
            }
        }
        finally
        {
            DestroyMenu(hMenu);
        }
    }

    private static IntPtr CreateSnapSpaceIcon()
    {
        // Programmatic 16x16 ARGB icon (#849BFF panes on #12151D background) with zero external file dependency.
        const int size = 16;
        uint[] pixels = new uint[size * size];
        const uint bg = 0xFF12151D;
        const uint accent = 0xFF849BFF;
        const uint secondary = 0xFF475788;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                uint c = bg;
                if (y is >= 2 and <= 13)
                {
                    if (x is >= 2 and <= 9)
                        c = accent;
                    else if (x is >= 11 and <= 13)
                        c = secondary;
                }
                pixels[y * size + x] = c;
            }
        }

        IntPtr hBitmap = CreateBitmap(size, size, 1, 32, pixels);
        IntPtr hMask = CreateBitmap(size, size, 1, 1, new uint[size]);
        try
        {
            var iconInfo = new ICONINFO
            {
                IsIcon = true,
                ColorBitmap = hBitmap,
                MaskBitmap = hMask
            };
            return CreateIconIndirect(ref iconInfo);
        }
        finally
        {
            if (hBitmap != IntPtr.Zero)
                DeleteObject(hBitmap);
            if (hMask != IntPtr.Zero)
                DeleteObject(hMask);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATAW
    {
        public uint Size;
        public IntPtr Hwnd;
        public uint Id;
        public uint Flags;
        public uint CallbackMessage;
        public IntPtr Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Tip;
        public uint State;
        public uint StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string Info;
        public uint TimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string InfoTitle;
        public uint InfoFlags;
        public Guid GuidItem;
        public IntPtr BalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ICONINFO
    {
        [MarshalAs(UnmanagedType.Bool)]
        public bool IsIcon;
        public int XHotspot;
        public int YHotspot;
        public IntPtr MaskBitmap;
        public IntPtr ColorBitmap;
    }

    [DllImport("shell32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Shell_NotifyIconW(uint dwMessage, [In] ref NOTIFYICONDATAW lpData);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AppendMenuW(IntPtr hMenu, uint uFlags, uint uIDNewItem, string lpNewItem);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint TrackPopupMenuEx(IntPtr hmenu, uint fuFlags, int x, int y, IntPtr hwnd, IntPtr lptpm);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyMenu(IntPtr hMenu);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr CreateIconIndirect([In] ref ICONINFO piconinfo);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("gdi32.dll", ExactSpelling = true)]
    private static extern IntPtr CreateBitmap(int nWidth, int nHeight, uint nPlanes, uint nBitCount, [In] uint[] lpBits);

    [DllImport("gdi32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr hObject);
}
