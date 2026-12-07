# Bàn giao dự án SnapSpace

**Trạng thái hiện tại:** Các phiên `S01`–`S07` đã hoàn tất và vượt qua kiểm thử tự động ở cả `Debug` và `Release` (`70/70` test đạt, 0 cảnh báo, 0 lỗi).

## Tóm tắt nền tảng hiện có
- **`SnapSpace.Core` (`net10.0`):** Hình học vật lý, `WindowModels`, `LayoutEngine` (9 bố cục dựng sẵn + `LayoutPresetManager` cho bố cục tùy chỉnh 1–8 vùng), `HotkeyModels`, `DragSessionStateMachine`, và `AppSettings`.
- **`SnapSpace.Windows` (`net10.0-windows`):** `SingleInstance`, `Win32WindowPlatform`, `WindowDiscoveryService`, `UndoHistory`, `WindowPlacementService`, `LayoutApplicationService`, `GlobalHotkeyService`, `ForegroundSnapService`, `DragMoveMonitorService`, `SettingsStore`, `StartupRegistrationService`.
- **`SnapSpace.App` (`net10.0-windows`, WPF):** Giao diện chính (`Bố cục`, `Cài đặt`), `ThemeManager`, `LayoutPreviewControl`, `CustomLayoutEditorWindow`, `QuickLayoutWindow`, `ZoneOverlayWindow`, `TrayIconService`.
- **Tests:** `SnapSpace.Core.Tests` (`35` test cases) và `SnapSpace.Windows.Tests` (`35` test cases).

## Bước tiếp theo
1. Thực hiện **Session 08 — Final Acceptance & Release v1.0** (`Gate A -> Gate B -> Gate C`) trên nhánh `feature/s08-release`.
2. Bổ sung icon ứng dụng, metadata `1.0.0`, tài liệu người dùng & release notes, đóng gói bản cài đặt/portable tự chứa (`win-x64`), đo benchmark thực tế, chạy toàn bộ hồi quy và merge PR hoàn tất v1.0.
