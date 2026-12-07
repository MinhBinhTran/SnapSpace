# Bàn giao dự án SnapSpace

**Trạng thái hiện tại:** Session 01 (`S01`), Session 02 (`S02 Core Window Engine`) và Session 03 (`S03 Layout Engine`: Gate A, Gate B, Gate C) đã hoàn tất và vượt qua kiểm thử tự động ở cả `Debug` và `Release` (`52/52` test đạt, 0 cảnh báo, 0 lỗi).

## Tóm tắt nền tảng hiện có
- **`SnapSpace.Core` (`net10.0`):** `LayoutDefaults`, `PhysicalRect`, `FrameOffsets`, `DpiScale`, `WindowModels`, cùng **Layout Engine** (`LayoutModels`, `BuiltInLayouts` với 9 bố cục dựng sẵn, `LayoutEngine` làm tròn deterministic và xuất `NormalizedBounds` dùng chung với preview).
- **`SnapSpace.Windows` (`net10.0-windows`):** `SingleInstance`, interop Win32/DWM/DPI x64 (`Win32WindowPlatform`), `WindowDiscoveryService`, `UndoHistory`, `WindowPlacementService` và `LayoutApplicationService`.
- **`SnapSpace.App` (`net10.0-windows`, WPF):** Shell native chrome, Dark Mode, góc bo Windows 11, accent `#849BFF`, manifest `PerMonitorV2` / `asInvoker`, Single Instance qua `Mutex`.
- **Tests:** `SnapSpace.Core.Tests` (`29` test cases) và `SnapSpace.Windows.Tests` (`23` test cases).

## Bước tiếp theo
1. Thực hiện **Session 04 — User Interface** (`Gate A -> Gate B -> Gate C`) trên nhánh `feature/s04-user-interface`.
2. Xây dựng giao diện WPF hoàn chỉnh (2 view `Bố cục` và `Cài đặt`, theme `Dark/Light/System`, live preview theo tỷ lệ màn hình, điều chỉnh gap, gán cửa sổ vào vùng, `Apply` / `Undo`, điều hướng bàn phím và automation labels).
