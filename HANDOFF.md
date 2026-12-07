# Bàn giao dự án SnapSpace

**Trạng thái hiện tại:** Các phiên `S01`–`S06` (`Foundation`, `Core Window Engine`, `Layout Engine`, `User Interface`, `Quick Snap Interaction`, `System Integration`) đã hoàn tất và vượt qua kiểm thử tự động ở cả `Debug` và `Release` (`65/65` test đạt, 0 cảnh báo, 0 lỗi).

## Tóm tắt nền tảng hiện có
- **`SnapSpace.Core` (`net10.0`):** Hình học vật lý, `WindowModels`, `LayoutEngine` (9 bố cục dựng sẵn), `HotkeyModels`, `DragSessionStateMachine`, và `AppSettings` (kèm DTO sẵn cho S07).
- **`SnapSpace.Windows` (`net10.0-windows`):** `SingleInstance` (kèm tín hiệu kích hoạt từ instance thứ hai), `Win32WindowPlatform`, `WindowDiscoveryService`, `UndoHistory`, `WindowPlacementService` (hỗ trợ animation 120–180ms tôn trọng reduce-motion), `LayoutApplicationService`, `GlobalHotkeyService`, `ForegroundSnapService`, `DragMoveMonitorService`, `SettingsStore` (ghi nguyên tử + `.bak`) và `StartupRegistrationService`.
- **`SnapSpace.App` (`net10.0-windows`, WPF):** Giao diện chính (`Bố cục`, `Cài đặt`), `ThemeManager`, `LayoutPreviewControl`, `QuickLayoutWindow`, `ZoneOverlayWindow` và `TrayIconService` (`Shell_NotifyIconW`).
- **Tests:** `SnapSpace.Core.Tests` (`31` test cases) và `SnapSpace.Windows.Tests` (`34` test cases).

## Bước tiếp theo
1. Thực hiện **Session 07 — Custom Layout & Presets** (`Gate A -> Gate B -> Gate C`) trên nhánh `feature/s07-custom-layouts`.
2. Thực hiện **Session 08 — Final Acceptance & Release v1.0** (`benchmark`, tài liệu người dùng, đóng gói bản phát hành cài đặt/portable, kiểm thử toàn diện).
