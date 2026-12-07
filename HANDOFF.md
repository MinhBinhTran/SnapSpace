# Bàn giao dự án SnapSpace

**Trạng thái hiện tại:** Hoàn tất toàn bộ lộ trình **S01–S08** cho **SnapSpace v1.0.0** (`win-x64` self-contained). Mọi kiểm thử tự động ở cả `Debug` và `Release` đều đạt `70/70` PASS (`0` cảnh báo, `0` lỗi).

## Tóm tắt nền tảng & tính năng v1.0
- **`SnapSpace.Core` (`net10.0`):** Hình học vật lý có dấu, bù viền DWM, quy đổi DPI, `LayoutEngine` (9 bố cục dựng sẵn), `LayoutPresetManager` (bố cục tùy chỉnh 1–8 vùng), `HotkeyModels`, `DragSessionStateMachine` và `AppSettings`.
- **`SnapSpace.Windows` (`net10.0-windows`):** `SingleInstance` (kèm tín hiệu kích hoạt từ instance thứ hai), `Win32WindowPlatform`, `WindowDiscoveryService`, `UndoHistory`, `WindowPlacementService` (animation 120–180ms tôn trọng reduce-motion), `LayoutApplicationService`, `GlobalHotkeyService`, `ForegroundSnapService`, `DragMoveMonitorService`, `SettingsStore` và `StartupRegistrationService`.
- **`SnapSpace.App` (`net10.0-windows`, WPF):** Giao diện `Bố cục` / `Cài đặt`, `ThemeManager` (`Dark/Light/System`), `LayoutPreviewControl`, `CustomLayoutEditorWindow`, `QuickLayoutWindow`, `ZoneOverlayWindow`, `TrayIconService` và icon ứng dụng đa độ phân giải.
- **Đóng gói (`packaging/`):** Script tạo bản **Portable** và **Per-User Installer/Uninstaller** `win-x64` self-contained (đã kiểm chứng cài đặt sạch -> chạy độc lập -> nâng cấp -> gỡ cài đặt).
- **Tài liệu:** [README.md](README.md), [docs/USER_GUIDE.md](docs/USER_GUIDE.md), [docs/RELEASE_NOTES_v1.0.md](docs/RELEASE_NOTES_v1.0.md).

## Hạng mục nghiệm thu thủ công còn lại cho chủ dự án
1. Kiểm chứng đa màn hình khác DPI trên phần cứng thực (`W11`, `Q07`).
2. Kiểm chứng khởi động cùng Windows sau khi đăng nhập lại thực tế (`I07`).
3. Nghiệm thu sử dụng thực tế hằng ngày (`R08`) và ký số Authenticode nếu phát hành rộng rãi (bản hiện tại là **Unsigned**).
