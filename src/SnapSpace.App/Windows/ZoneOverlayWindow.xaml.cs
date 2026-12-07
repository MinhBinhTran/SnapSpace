using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using SnapSpace.Core.Geometry;
using SnapSpace.Core.Layouts;

namespace SnapSpace.App.Windows;

public partial class ZoneOverlayWindow : Window
{
    private const int GwlExStyle = -20;
    private const long WsExTransparent = 0x0000_0020L;
    private const long WsExToolWindow = 0x0000_0080L;
    private const long WsExNoActivate = 0x0800_0000L;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpShowWindow = 0x0040;
    private static readonly IntPtr HwndTopMost = new(-1);

    public ZoneOverlayWindow()
    {
        InitializeComponent();
    }

    public void ShowOverlay(PhysicalRect workArea, ComputedLayout layout, int? hoveredZoneIndex)
    {
        PreviewControl.Layout = layout;
        PreviewControl.HighlightedZoneIndex = hoveredZoneIndex;

        if (!IsVisible)
            Show();

        IntPtr handle = new WindowInteropHelper(this).Handle;
        if (handle != IntPtr.Zero)
        {
            SetWindowPos(
                handle,
                HwndTopMost,
                workArea.Left,
                workArea.Top,
                workArea.Width,
                workArea.Height,
                SwpNoActivate | SwpShowWindow);
        }
    }

    public void HideOverlay()
    {
        PreviewControl.HighlightedZoneIndex = null;
        if (IsVisible)
            Hide();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        IntPtr handle = new WindowInteropHelper(this).Handle;
        if (handle != IntPtr.Zero)
        {
            long exStyle = GetWindowLongPtrW(handle, GwlExStyle).ToInt64();
            exStyle |= WsExTransparent | WsExToolWindow | WsExNoActivate;
            SetWindowLongPtrW(handle, GwlExStyle, new IntPtr(exStyle));
        }
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr GetWindowLongPtrW(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr SetWindowLongPtrW(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(
        IntPtr hWnd,
        IntPtr hWndInsertAfter,
        int x,
        int y,
        int cx,
        int cy,
        uint uFlags);
}
