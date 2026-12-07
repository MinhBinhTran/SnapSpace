# Bàn giao dự án SnapSpace

**Trạng thái hiện tại:** Session 01 (`S01`) và Session 02 (`S02 Core Window Engine`: Gate A, Gate B, Gate C) đã hoàn tất và vượt qua kiểm thử tự động ở cả `Debug` và `Release` (`33/33` test đạt, 0 cảnh báo, 0 lỗi).

## Tóm tắt nền tảng hiện có
- **`SnapSpace.Core` (`net10.0`):** `LayoutDefaults`, hình học tọa độ vật lý có dấu (`PhysicalRect`), bù viền bất đối xứng (`FrameOffsets`), quy đổi DPI (`DpiScale`) và các mô hình kết quả/danh tính cửa sổ (`WindowModels`). Độc lập hoàn toàn với WPF và Win32.
- **`SnapSpace.Windows` (`net10.0-windows`):** `SingleInstance`, tầng P/Invoke Win32/DWM/SHCore x64 (`NativeTypes`, `NativeMethods`, `IWindowPlatform`, `Win32WindowPlatform`), `WindowDiscoveryService`, `UndoHistory` và `WindowPlacementService` (hỗ trợ bù viền từng cạnh, hiệu chỉnh DPI có điều kiện tối đa 1 lượt, tuần tự hóa thao tác và Undo theo transaction).
- **`SnapSpace.App` (`net10.0-windows`, WPF):** Shell native chrome, Dark Mode, góc bo Windows 11, accent `#849BFF`, manifest `PerMonitorV2` / `asInvoker`, Single Instance qua `Mutex`.
- **Tests:** `SnapSpace.Core.Tests` (`11` test cases) và `SnapSpace.Windows.Tests` (`22` test cases, bao gồm tích hợp Win32/DWM thực tế trên cửa sổ thử nghiệm chuyên dụng).

## Bước tiếp theo
1. Thực hiện **Session 03 — Layout Engine** (`Gate A -> Gate B -> Gate C`) trên nhánh `feature/s03-layout-engine`.
2. Triển khai mô hình zone, 9 bố cục dựng sẵn (`50:50`, `67:33`, `33:67`, `three-columns`, `main-and-two`, `grid-2x2`, `top-bottom`, `full-inset`, `centered`), làm tròn ranh giới deterministic và kết nối với `WindowPlacementService`.
