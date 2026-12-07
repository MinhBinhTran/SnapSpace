using System.Runtime.InteropServices;
using SnapSpace.Core;
using SnapSpace.Core.Geometry;
using SnapSpace.Core.Windows;
using SnapSpace.Windows.Engine;
using SnapSpace.Windows.Native;
using Xunit;

namespace SnapSpace.Windows.Tests;

public class Win32WindowIntegrationTests
{
    [Fact]
    [Trait("Category", "InteractiveDesktop")]
    public async Task PlacesAndUndoesDedicatedRealWin32WindowsWithinOnePixelVisibleTolerance()
    {
        // excludedProcessId = 0 allows inspecting our own explicitly created test windows.
        // Constructing Win32WindowPlatform first ensures PerMonitorV2 DPI awareness before creating HWNDs.
        var platform = new Win32WindowPlatform(excludedProcessId: 0);
        using var host = new DedicatedWin32WindowHost();
        IntPtr hwnd1 = host.CreateWindow("SnapSpace Test Left", 120, 120, 520, 400);
        IntPtr hwnd2 = host.CreateWindow("SnapSpace Test Right", 220, 180, 520, 400);
        var discovery = new WindowDiscoveryService(platform);
        var placement = new WindowPlacementService(
            platform,
            discovery,
            new WindowPlacementOptions(SettleDelayMs: 40, MaxSettleChecks: 4));

        IReadOnlyList<MonitorInfo> monitors = platform.EnumerateMonitors();
        Assert.NotEmpty(monitors);
        MonitorInfo primary = monitors.FirstOrDefault(m => m.IsPrimary) ?? monitors[0];
        Assert.True(primary.WorkArea.IsValid);
        Assert.True(primary.Dpi.IsValid);

        RawWindowRecord? raw1 = platform.InspectWindow(hwnd1.ToInt64());
        RawWindowRecord? raw2 = platform.InspectWindow(hwnd2.ToInt64());
        Assert.NotNull(raw1);
        Assert.NotNull(raw2);

        PhysicalRect? preVisible1 = raw1.VisibleBounds;
        PhysicalRect? preVisible2 = raw2.VisibleBounds;

        int outerPx = primary.Dpi.ScaleX(LayoutDefaults.OuterGapDip);
        int innerPx = primary.Dpi.ScaleX(LayoutDefaults.InnerGapDip);
        int availableW = primary.WorkArea.Width - (outerPx * 2);
        int partitionW = availableW - innerPx;
        int leftW = (int)Math.Round(partitionW * (LayoutDefaults.PrimaryPanePercent / 100.0), MidpointRounding.AwayFromZero);
        int rightW = partitionW - leftW;

        var target1 = new PhysicalRect(
            primary.WorkArea.Left + outerPx,
            primary.WorkArea.Top + outerPx,
            primary.WorkArea.Left + outerPx + leftW,
            primary.WorkArea.Bottom - outerPx);
        var target2 = new PhysicalRect(
            target1.Right + innerPx,
            primary.WorkArea.Top + outerPx,
            target1.Right + innerPx + rightW,
            primary.WorkArea.Bottom - outerPx);

        var ct = TestContext.Current.CancellationToken;
        BatchPlacementResult batch = await placement.ApplyBatchAsync(
            [
                new WindowPlacementRequest(raw1.Identity, target1, primary.Id),
                new WindowPlacementRequest(raw2.Identity, target2, primary.Id),
                new WindowPlacementRequest(new WindowIdentity(0x7FFF_FFFF, 999999, 1, null), target1, primary.Id)
            ],
            ct);

        Assert.Equal(3, batch.Outcomes.Count);
        Assert.Equal(PlacementStatus.ExactSuccess, batch.Outcomes[0].Status);
        Assert.Equal(PlacementStatus.ExactSuccess, batch.Outcomes[1].Status);
        Assert.Equal(PlacementStatus.Skipped, batch.Outcomes[2].Status);
        Assert.Equal(PlacementReasonCode.InvalidIdentity, batch.Outcomes[2].ReasonCode);

        Assert.NotNull(batch.Outcomes[0].MaxEdgeDeviationPx);
        Assert.NotNull(batch.Outcomes[1].MaxEdgeDeviationPx);
        Assert.InRange(batch.Outcomes[0].MaxEdgeDeviationPx!.Value, 0, 1);
        Assert.InRange(batch.Outcomes[1].MaxEdgeDeviationPx!.Value, 0, 1);
        Assert.True(batch.UndoSnapshotRecorded);

        UndoTransactionResult? undo = await placement.UndoLastAsync(ct);
        Assert.NotNull(undo);
        Assert.Equal(2, undo.Outcomes.Count);
        Assert.All(undo.Outcomes, o => Assert.Equal(PlacementStatus.ExactSuccess, o.Status));

        await Task.Delay(50, ct);
        RawWindowRecord? restored1 = platform.InspectWindow(hwnd1.ToInt64());
        RawWindowRecord? restored2 = platform.InspectWindow(hwnd2.ToInt64());
        Assert.NotNull(restored1);
        Assert.NotNull(restored2);
        if (preVisible1.HasValue && restored1.VisibleBounds.HasValue)
            Assert.InRange(preVisible1.Value.MaxEdgeDeviation(restored1.VisibleBounds.Value), 0, 1);
        if (preVisible2.HasValue && restored2.VisibleBounds.HasValue)
            Assert.InRange(preVisible2.Value.MaxEdgeDeviation(restored2.VisibleBounds.Value), 0, 1);
    }

    private sealed class DedicatedWin32WindowHost : IDisposable
    {
        private const uint WsOverlappedWindow = 0x00CF_0000;
        private const uint WsVisible = 0x1000_0000;
        private const int SwShowNoActivate = 4;
        private const uint WmUserCreate = 0x0400 + 1;
        private const uint WmUserDestroyAll = 0x0400 + 2;
        private const uint WmQuit = 0x0012;

        private readonly string className = $"SnapSpaceTestHost_{Guid.NewGuid():N}";
        private readonly ManualResetEventSlim ready = new(false);
        private readonly Thread uiThread;
        private readonly List<IntPtr> windows = new();
        private WndProcDelegate? wndProcDelegate;
        private uint threadId;
        private Exception? startupError;

        public DedicatedWin32WindowHost()
        {
            uiThread = new Thread(RunMessageLoop)
            {
                IsBackground = true,
                Name = "SnapSpace.Win32TestHost"
            };
            uiThread.SetApartmentState(ApartmentState.STA);
            uiThread.Start();
            ready.Wait();
            if (startupError is not null)
                throw startupError;
        }

        public IntPtr CreateWindow(string title, int x, int y, int width, int height)
        {
            var tcs = new TaskCompletionSource<IntPtr>(TaskCreationOptions.RunContinuationsAsynchronously);
            var spec = new CreateSpec(title, x, y, width, height, tcs);
            GCHandle handle = GCHandle.Alloc(spec);
            if (!PostThreadMessageW(threadId, WmUserCreate, GCHandle.ToIntPtr(handle), IntPtr.Zero))
            {
                handle.Free();
                throw new InvalidOperationException("Failed to post create window message.");
            }

            return tcs.Task.GetAwaiter().GetResult();
        }

        public void Dispose()
        {
            if (threadId != 0)
            {
                PostThreadMessageW(threadId, WmUserDestroyAll, IntPtr.Zero, IntPtr.Zero);
                PostThreadMessageW(threadId, WmQuit, IntPtr.Zero, IntPtr.Zero);
                uiThread.Join(TimeSpan.FromSeconds(3));
            }
            ready.Dispose();
        }

        private void RunMessageLoop()
        {
            try
            {
                threadId = GetCurrentThreadId();
                wndProcDelegate = DefWindowProcW;
                IntPtr hInstance = GetModuleHandleW(null);
                var wc = new WNDCLASSEXW
                {
                    CbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
                    LpfnWndProc = Marshal.GetFunctionPointerForDelegate(wndProcDelegate),
                    HInstance = hInstance,
                    LpszClassName = className
                };

                if (RegisterClassExW(ref wc) == 0)
                    throw new InvalidOperationException($"RegisterClassExW failed ({Marshal.GetLastWin32Error()}).");
            }
            catch (Exception ex)
            {
                startupError = ex;
                ready.Set();
                return;
            }

            ready.Set();

            while (GetMessageW(out MSG msg, IntPtr.Zero, 0, 0) > 0)
            {
                if (msg.Message == WmUserCreate)
                {
                    var gc = GCHandle.FromIntPtr(msg.WParam);
                    var spec = (CreateSpec)gc.Target!;
                    gc.Free();

                    try
                    {
                        IntPtr hwnd = CreateWindowExW(
                            0,
                            className,
                            spec.Title,
                            WsOverlappedWindow | WsVisible,
                            spec.X,
                            spec.Y,
                            spec.Width,
                            spec.Height,
                            IntPtr.Zero,
                            IntPtr.Zero,
                            GetModuleHandleW(null),
                            IntPtr.Zero);
                        if (hwnd == IntPtr.Zero)
                            throw new InvalidOperationException($"CreateWindowExW failed ({Marshal.GetLastWin32Error()}).");

                        ShowWindow(hwnd, SwShowNoActivate);
                        windows.Add(hwnd);
                        spec.Tcs.SetResult(hwnd);
                    }
                    catch (Exception ex)
                    {
                        spec.Tcs.SetException(ex);
                    }
                    continue;
                }

                if (msg.Message == WmUserDestroyAll)
                {
                    foreach (IntPtr hwnd in windows)
                        DestroyWindow(hwnd);
                    windows.Clear();
                    UnregisterClassW(className, GetModuleHandleW(null));
                    continue;
                }

                TranslateMessage(ref msg);
                DispatchMessageW(ref msg);
            }
        }

        private sealed record CreateSpec(
            string Title,
            int X,
            int Y,
            int Width,
            int Height,
            TaskCompletionSource<IntPtr> Tcs);

        private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WNDCLASSEXW
        {
            public uint CbSize;
            public uint Style;
            public IntPtr LpfnWndProc;
            public int CbClsExtra;
            public int CbWndExtra;
            public IntPtr HInstance;
            public IntPtr HIcon;
            public IntPtr HCursor;
            public IntPtr HbrBackground;
            public string? LpszMenuName;
            public string LpszClassName;
            public IntPtr HIconSm;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG
        {
            public IntPtr Hwnd;
            public uint Message;
            public IntPtr WParam;
            public IntPtr LParam;
            public uint Time;
            public POINT Pt;
        }

        [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern ushort RegisterClassExW(ref WNDCLASSEXW lpwcx);

        [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnregisterClassW(string lpClassName, IntPtr hInstance);

        [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWindowExW(
            uint dwExStyle,
            string lpClassName,
            string lpWindowName,
            uint dwStyle,
            int x,
            int y,
            int nWidth,
            int nHeight,
            IntPtr hWndParent,
            IntPtr hMenu,
            IntPtr hInstance,
            IntPtr lpParam);

        [DllImport("user32.dll", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyWindow(IntPtr hWnd);

        [DllImport("user32.dll", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern int GetMessageW(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

        [DllImport("user32.dll", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool TranslateMessage(ref MSG lpMsg);

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern IntPtr DispatchMessageW(ref MSG lpMsg);

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern IntPtr DefWindowProcW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PostThreadMessageW(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", ExactSpelling = true)]
        private static extern uint GetCurrentThreadId();

        [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandleW(string? lpModuleName);
    }
}
