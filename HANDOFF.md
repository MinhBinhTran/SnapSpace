# Bàn giao dự án SnapSpace

**Trạng thái hiện tại:** Các phiên `S01` (Foundation), `S02` (Core Window Engine), `S03` (Layout Engine), `S04` (User Interface) và `S05` (Quick Snap Interaction) đã hoàn tất và vượt qua kiểm thử tự động ở cả `Debug` và `Release` (`60/60` test đạt, 0 cảnh báo, 0 lỗi).

## Tóm tắt nền tảng hiện có
- **`SnapSpace.Core` (`net10.0`):** Hình học vật lý, `WindowModels`, `LayoutEngine` (9 bố cục dựng sẵn), `HotkeyModels` và `DragSessionStateMachine`.
- **`SnapSpace.Windows` (`net10.0-windows`):** `SingleInstance`, `Win32WindowPlatform`, `WindowDiscoveryService`, `UndoHistory`, `WindowPlacementService`, `LayoutApplicationService`, `GlobalHotkeyService`, `ForegroundSnapService` và `DragMoveMonitorService` (`SetWinEventHook` out-of-context).
- **`SnapSpace.App` (`net10.0-windows`, WPF):** Giao diện chính (`Bố cục`, `Cài đặt`), `ThemeManager` (`Dark/Light/System`), `LayoutPreviewControl`, `QuickLayoutWindow` (`Ctrl+Alt+Space`) và `ZoneOverlayWindow` (`Shift + drag`).
- **Tests:** `SnapSpace.Core.Tests` (`31` test cases) và `SnapSpace.Windows.Tests` (`29` test cases).

## Bước tiếp theo
1. Thực hiện **Session 06 — System Integration** (`Gate A -> Gate B -> Gate C`) trên nhánh `feature/s06-system-integration`.
2. Triển khai lưu cấu hình nguyên tử (`%LOCALAPPDATA%\SnapSpace\settings.json`), khay hệ thống (`Shell_NotifyIconW`), `Start with Windows` (HKCU Run), kích hoạt lại instance từ khay hệ thống và hiệu ứng chuyển tiếp giới hạn thời gian (`120–180ms`, tôn trọng reduce-motion).
