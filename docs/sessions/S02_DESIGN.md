# Session 02 — Thiết kế kỹ thuật Core Window Engine (Gate A)

## 1. Mục tiêu và ranh giới kiến trúc
Thiết kế và triển khai **Core Window Engine** cho SnapSpace với mục tiêu:
- Liệt kê, lọc và đánh giá tính hợp lệ của cửa sổ cấp cao (`top-level windows`).
- Đọc hình học màn hình (`rcMonitor`, `rcWork`), DPI từng màn hình đích, và bù viền DWM bất đối xứng theo từng cạnh.
- Đặt cửa sổ vào vùng đích (`TargetVisibleBounds`) với sai số tối đa `<= 1` pixel vật lý trên các cửa sổ hỗ trợ.
- Chụp trạng thái trước khi thay đổi (`WINDOWPLACEMENT` + bounds + identity) và hỗ trợ Undo theo transaction.
- Bảo toàn tuyệt đối **Windows Snap** gốc, chạy quyền `asInvoker`, không tạo thay đổi ngoài danh sách cửa sổ đích.

### Phân chia trách nhiệm theo project
- `SnapSpace.Core` (`net10.0`, không phụ thuộc WPF/Win32):
  - `Geometry/PhysicalRect.cs`: hình chữ nhật tọa độ vật lý có dấu (`Left`, `Top`, `Right`, `Bottom`), kiểm tra tràn số, chứa/giao, dịch chuyển, tính độ lệch cạnh tối đa.
  - `Geometry/FrameOffsets.cs`: độ lệch 4 cạnh giữa `GetWindowRect` và `DWMWA_EXTENDED_FRAME_BOUNDS`, chuyển đổi thuận/nghịch giữa visible bounds và native bounds.
  - `Geometry/DpiScale.cs`: quy đổi DIP (chuẩn 96 DPI) sang pixel vật lý theo quy tắc làm tròn gần nhất, hòa làm tròn ra xa số 0 (`round(dip * dpi / 96)`).
  - `Windows/WindowModels.cs`: các kiểu bất biến cho màn hình (`MonitorInfo`), danh tính cửa sổ (`WindowIdentity`), trạng thái trực quan (`WindowVisualState`), lý do bỏ qua (`WindowSkipReason`), kết quả đặt cửa sổ (`WindowPlacementRequest`, `WindowPlacementOutcome`, `BatchPlacementResult`) và kết quả Undo (`UndoWindowOutcome`, `UndoTransactionResult`).
- `SnapSpace.Windows` (`net10.0-windows`, phụ thuộc `SnapSpace.Core`):
  - `Native/NativeTypes.cs` & `Native/NativeMethods.cs`: P/Invoke x64 chuẩn xác cho `user32.dll`, `dwmapi.dll`, `shcore.dll`, `kernel32.dll`, `advapi32.dll`.
  - `Native/IWindowPlatform.cs` & `Native/Win32WindowPlatform.cs`: lớp trừu tượng cô lập Win32/DWM để kiểm thử deterministic và kiểm thử tích hợp thực tế.
  - `Engine/WindowDiscoveryService.cs`: liệt kê và lọc điều kiện cửa sổ theo thứ tự ưu tiên rõ ràng.
  - `Engine/UndoHistory.cs`: ngăn xếp Undo trong bộ nhớ (mặc định tối đa 10 transaction, không lưu HWND qua restart).
  - `Engine/WindowPlacementService.cs`: luồng đặt cửa sổ theo batch, bù viền DWM, tối đa 1 lượt hiệu chỉnh khi đổi DPI, tuần tự hóa thao tác qua `SemaphoreSlim(1, 1)` và Undo theo transaction.

## 2. Hợp đồng Win32 / DWM / DPI (x64)

### 2.1 Kiểu cấu trúc P/Invoke
| Struct | Kích thước x64 | Trường chính | Ghi chú |
|---|---:|---|---|
| `RECT` | 16 bytes | `Left, Top, Right, Bottom` (`int`) | `Left/Top` inclusive, `Right/Bottom` exclusive |
| `POINT` | 8 bytes | `X, Y` (`int`) | Tọa độ có dấu |
| `WINDOWPLACEMENT` | 44 bytes | `Length, Flags, ShowCmd, MinPosition, MaxPosition, NormalPosition` | Khởi tạo `Length = 44` trước khi gọi `GetWindowPlacement` / `SetWindowPlacement` |
| `MONITORINFOEXW` | 104 bytes | `Size, Monitor, Work, Flags, DeviceName[32]` | `CharSet.Unicode`, `Size = 104` |
| `FILETIME` | 8 bytes | `LowDateTime, HighDateTime` (`uint`) | Dùng cùng `GetProcessTimes` cho `ProcessCreationTimeUtcFileTime` |

### 2.2 API hệ thống sử dụng
- **Liệt kê & kiểm tra cửa sổ (`user32.dll`):**
  - `EnumWindows`, `IsWindow`, `IsWindowVisible`, `IsIconic`, `IsZoomed`, `GetWindowTextLengthW`, `GetWindowTextW`, `GetClassNameW`, `GetWindowLongPtrW` (bắt buộc trên x64 với guard `IntPtr.Size == 8`), `GetWindow`, `GetWindowThreadProcessId`, `GetForegroundWindow`, `GetShellWindow`, `GetDesktopWindow`.
  - `GetWindowRect`, `GetWindowPlacement`, `SetWindowPlacement`, `SetWindowPos`, `ShowWindowAsync`, `SendMessageTimeoutW` (`SMTO_ABORTIFHUNG | SMTO_BLOCK`).
- **DWM (`dwmapi.dll`):**
  - `DwmGetWindowAttribute` với `DWMWA_EXTENDED_FRAME_BOUNDS = 9` và `DWMWA_CLOAKED = 14`.
- **Màn hình & DPI (`user32.dll`, `shcore.dll`):**
  - `EnumDisplayMonitors`, `MonitorFromWindow`, `MonitorFromRect`, `GetMonitorInfoW`, `GetDpiForMonitor` (`MDT_EFFECTIVE_DPI = 0`), `GetDpiForSystem`.
- **Danh tính & quyền truy cập (`kernel32.dll`, `advapi32.dll`):**
  - `OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION)`, `GetProcessTimes`, `OpenProcessToken(TOKEN_QUERY)`, `GetTokenInformation(TokenElevation)`, `CloseHandle`.

## 3. Công thức hình học, DPI và bù viền

### 3.1 Quy đổi DPI (làm tròn 1 lần tại biên màn hình đích)
- Công thức: `gapPx = checked((int)(((long)gapDip * dpi + 48L) / 96L))` với `gapDip >= 0`, `dpi > 0`.
- Bảng chuẩn cho `OuterGapDip = 14`, `InnerGapDip = 12`:
  - `96 DPI (100%)`: Outer = `14 px`, Inner = `12 px`
  - `120 DPI (125%)`: Outer = `18 px`, Inner = `15 px`
  - `144 DPI (150%)`: Outer = `21 px`, Inner = `18 px`
  - `168 DPI (175%)`: Outer = `25 px`, Inner = `21 px`
  - `192 DPI (200%)`: Outer = `28 px`, Inner = `24 px`

### 3.2 Bù viền bất đối xứng theo từng cạnh
Với `N = GetWindowRect`, `V = DWMWA_EXTENDED_FRAME_BOUNDS`, `T = TargetVisibleBounds`:
```text
leftOffset   = V.Left   - N.Left
topOffset    = V.Top    - N.Top
rightOffset  = N.Right  - V.Right
bottomOffset = N.Bottom - V.Bottom

nativeTarget = (
    T.Left   - leftOffset,
    T.Top    - topOffset,
    T.Right  + rightOffset,
    T.Bottom + bottomOffset
)
```
Ví dụ kiểm chứng (§4.3): `N=(92,100,908,708)`, `V=(100,100,900,700)` → `offsets=(8,0,8,8)`. Với `T=(14,14,1000,700)` → `nativeTarget=(6,14,1008,708)`.

## 4. Chính sách lọc, trạng thái và lỗi

### 4.1 Thứ tự lọc `WindowDiscoveryService`
1. `InvalidHandle` (`!IsWindow`)
2. `OwnProcess` (`ProcessId == CurrentProcessId`)
3. `ShellOrDesktop` (Shell/Desktop/Progman/WorkerW/Shell_TrayWnd)
4. `Invisible` (`!IsVisible`)
5. `Cloaked` (`DWMWA_CLOAKED != 0`)
6. `ToolWindow` (`WS_EX_TOOLWINDOW` không có `WS_EX_APPWINDOW`)
7. `OwnedWindow` (`OwnerHandle != 0` và không phải app window độc lập)
8. `AccessDenied` (elevated so với tiến trình hiện tại hoặc bị từ chối truy cập token/process)
9. `Minimized` (`IsIconic`)
10. `Fullscreen` (chiếm toàn bộ `MonitorBounds` và không có `WS_CAPTION`)
11. `MaximizedUnsupported` (khi `!options.IncludeMaximized`)
12. `NonResizable` (`(Style & WS_THICKFRAME) == 0` khi `!options.IncludeNonResizable`)
13. `ZeroOrInvalidBounds` (`!NativeBounds.IsValid`)

Lưu ý: Không loại bỏ cửa sổ chỉ vì `Title` rỗng.

### 4.2 Luồng đặt cửa sổ & Undo
1. Tuần tự hóa toàn bộ `ApplyBatchAsync` và `UndoLastAsync` bằng `SemaphoreSlim(1, 1)`.
2. Với mỗi yêu cầu:
   - Kiểm tra `TargetVisibleBounds.IsValid`.
   - Tìm monitor đích (`TargetMonitorId` hoặc `MonitorFromRect`), kiểm tra `WorkArea.Contains(TargetVisibleBounds)`.
   - Kiểm tra lại cửa sổ thực tế (`InspectWindow`), đối chiếu `WindowIdentity.Matches` (bao gồm `Handle`, `ProcessId`, `ThreadId`, `ProcessCreationTimeUtcFileTime`).
   - Kiểm tra khả năng phản hồi (`IsWindowAlive` với `SendMessageTimeoutW`, timeout mặc định `250 ms`).
   - Chụp `WINDOWPLACEMENT` + bounds trước khi thay đổi.
   - Nếu đang maximized và `AllowRestoreMaximized == true`: gọi `ShowWindowAsync(SW_RESTORE)` và chờ có giới hạn (`RestoreTimeoutMs = 300 ms`).
   - Tính `FrameOffsets` từ DWM (nếu DWM lỗi thì dùng `FrameOffsets.Zero` và đánh dấu `DwmUnavailable` / `PartialOrDegraded`).
   - Gọi `SetWindowPos` với `SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER` (không kích hoạt hay đổi Z-order).
   - Chờ ổn định ngắn (`SettleDelayMs = 35 ms`, tối đa `MaxSettleChecks = 3`), đọc lại DWM bounds.
   - Nếu đổi monitor/DPI khiến `FrameOffsets` thay đổi và `MaxEdgeDeviationPx > 1`: thực hiện **tối đa 1 lượt hiệu chỉnh có điều kiện**, không lặp vô hạn.
   - Nếu sai lệch `> 1 px` do min-size của app hoặc DWM không sẵn sàng: phân loại `PartialOrDegraded` với `SizeConstraint` / `DwmUnavailable`, vẫn giữ `StateModified = true` nếu hình học/trạng thái đã thay đổi để Undo khôi phục được.
3. Chỉ ghi `UndoTransaction` vào `UndoHistory` nếu có ít nhất 1 cửa sổ thay đổi (`modifiedSnapshots.Count > 0`).
4. Khi `UndoLastAsync`: kiểm tra lại `WindowIdentity.Matches`, sự tồn tại của monitor gốc, độ phản hồi, rồi khôi phục bằng `SetWindowPlacement` (dùng `SW_SHOWNOACTIVATE` cho cửa sổ thường đang hiển thị để tránh cướp focus).

## 5. Danh sách tệp triển khai S02 (Gate B)
- `src/SnapSpace.Core/Geometry/PhysicalRect.cs`
- `src/SnapSpace.Core/Geometry/FrameOffsets.cs`
- `src/SnapSpace.Core/Geometry/DpiScale.cs`
- `src/SnapSpace.Core/Windows/WindowModels.cs`
- `src/SnapSpace.Windows/Native/NativeTypes.cs`
- `src/SnapSpace.Windows/Native/NativeMethods.cs`
- `src/SnapSpace.Windows/Native/IWindowPlatform.cs`
- `src/SnapSpace.Windows/Native/Win32WindowPlatform.cs`
- `src/SnapSpace.Windows/Engine/WindowDiscoveryService.cs`
- `src/SnapSpace.Windows/Engine/UndoHistory.cs`
- `src/SnapSpace.Windows/Engine/WindowPlacementService.cs`
- `tests/SnapSpace.Core.Tests/PhysicalRectTests.cs`
- `tests/SnapSpace.Core.Tests/FrameOffsetsTests.cs`
- `tests/SnapSpace.Core.Tests/DpiScaleTests.cs`
- `tests/SnapSpace.Windows.Tests/Fakes/FakeWindowPlatform.cs`
- `tests/SnapSpace.Windows.Tests/NativeStructLayoutTests.cs`
- `tests/SnapSpace.Windows.Tests/WindowDiscoveryTests.cs`
- `tests/SnapSpace.Windows.Tests/WindowPlacementServiceTests.cs`
- `tests/SnapSpace.Windows.Tests/Win32WindowIntegrationTests.cs`

## 6. Kế hoạch kiểm thử (`W01–W18`)
- `W01`: Kích thước struct Win32 x64 (`NativeStructLayoutTests`).
- `W02–W04`: Lọc hợp lệ/bị loại, trạng thái cửa sổ, HWND đóng/không hợp lệ (`WindowDiscoveryTests`).
- `W05, W07, W08, W11–W18`: Đối chiếu danh tính, bù viền bất đối xứng, work area/tọa độ âm, hiệu chỉnh DPI chéo màn hình (fake), kẹp kích thước tối thiểu, bảo toàn focus/Z-order, cửa sổ treo/timeout, Undo thường và partial batch, mất monitor/đóng cửa sổ khi Apply/Undo, tuần tự hóa thao tác đồng thời (`WindowPlacementServiceTests`).
- `W06, W09`: Hình học tọa độ có dấu và quy đổi 5 mức DPI (`PhysicalRectTests`, `DpiScaleTests`).
- `W10, W13, W15, W16` (tích hợp desktop thật): Tạo cửa sổ Win32 chuyên dụng riêng trên thread message-loop riêng, đặt 1 và 2 cửa sổ thực tế qua DWM + `SetWindowPos`, đo sai số từng cạnh visible `<= 1 px`, kiểm tra Undo `SetWindowPlacement` và dọn sạch HWND trong `finally`.
- `W11` (mixed-DPI trên phần cứng nhiều màn hình): Nếu máy chỉ có 1 màn hình, ghi `PENDING` cho phần cứng đa màn hình và `PASS` cho logic đơn vị trên `FakeWindowPlatform`.
