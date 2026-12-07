# Bàn giao dự án SnapSpace

**Trạng thái hiện tại:** Các phiên `S01` (Foundation), `S02` (Core Window Engine), `S03` (Layout Engine) và `S04` (User Interface) đã hoàn tất và vượt qua kiểm thử tự động ở cả `Debug` và `Release` (`55/55` test đạt, 0 cảnh báo, 0 lỗi).

## Tóm tắt nền tảng hiện có
- **`SnapSpace.Core` (`net10.0`):** `LayoutDefaults`, hình học tọa độ vật lý (`PhysicalRect`, `FrameOffsets`, `DpiScale`), mô hình cửa sổ (`WindowModels`) và **Layout Engine** (`BuiltInLayouts` với 9 bố cục dựng sẵn, `LayoutEngine` làm tròn deterministic).
- **`SnapSpace.Windows` (`net10.0-windows`):** `SingleInstance`, interop Win32/DWM/DPI x64 (`Win32WindowPlatform`), `WindowDiscoveryService`, `UndoHistory`, `WindowPlacementService` và `LayoutApplicationService`.
- **`SnapSpace.App` (`net10.0-windows`, WPF):** Giao diện 2 view (`Bố cục`, `Cài đặt`), theme `Dark/Light/System` với accent `#849BFF`, `LayoutPreviewControl` dùng `NormalizedBounds`, chọn màn hình, chỉnh gap `Outer/Inner`, gán cửa sổ vào vùng, `Áp dụng`/`Hoàn tác`, điều hướng bàn phím và UIA labels.
- **Tests:** `SnapSpace.Core.Tests` (`29` test cases) và `SnapSpace.Windows.Tests` (`26` test cases).

## Bước tiếp theo
1. Thực hiện **Session 05 — Quick Snap Interaction** (`Gate A -> Gate B -> Gate C`) trên nhánh `feature/s05-quick-snap`.
2. Triển khai phím tắt toàn cục (`RegisterHotKey`), `Quick Layout` popup, `Shift + drag` zone overlay theo từng màn hình/DPI và thao tác kéo thả vào vùng mà không ảnh hưởng Windows Snap gốc.
