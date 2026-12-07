# Bàn giao dự án SnapSpace

**Trạng thái hiện tại:** Đã hoàn tất **S01–S08** và **S09 (Khắc phục kiểm toán độc lập & Ổn định hóa)** cho **SnapSpace v1.0.0** (`win-x64` self-contained, **Release Candidate — Unsigned**, chưa phát hành stable release công khai cho tới khi chủ dự án hoàn tất nghiệm thu thực tế).

## Tóm tắt nền tảng & tính năng v1.0 (sau S09)
- **`SnapSpace.Core` (`net10.0`):** Hình học vật lý có dấu, bù viền DWM, quy đổi DPI, `LayoutEngine` (9 bố cục dựng sẵn), `LayoutPresetManager` (14 mẫu tùy chỉnh 1–8 vùng, `LayoutPresetEditorSession` bảo toàn hình học khi sửa/đổi tên), `HotkeyModels`, `DragSessionStateMachine` (mixed-DPI tolerance & `EndWithFinalSample`) và `AppSettings` (bao gồm `HasCompletedStartupConsent`).
- **`SnapSpace.Windows` (`net10.0-windows`):** `SingleInstance` (hỗ trợ `--shutdown-running` / `ShutdownRequested`), `Win32WindowPlatform`, `WindowDiscoveryService`, `UndoHistory`, `WindowPlacementService` (bảo toàn snapshot khi hủy/lỗi, kiểm tra lại `WindowIdentity`, xác minh hình học sau hoàn tác), `LayoutApplicationService`, `GlobalHotkeyService`, `ForegroundSnapService`, `DragMoveMonitorService` (tuần tự hóa callback bằng `stateLock` + `generation` + `SequenceId`), `SettingsStore` và `StartupRegistrationService`.
- **`SnapSpace.App` (`net10.0-windows`, WPF):** Giao diện `Bố cục` / `Cài đặt` (phím tắt cấu hình được + khôi phục xung đột), `ThemeManager` (tự động cập nhật theo `WM_SETTINGCHANGE`), xử lý `WM_DISPLAYCHANGE`, `CustomLayoutEditorWindow` (1–8 vùng, giữ nguyên cấu trúc khi chỉ đổi tên/không sửa), `QuickLayoutWindow` (lựa chọn tường minh), `ZoneOverlayWindow`, `TrayIconService` và vòng đời đóng/mở an toàn khi bật/tắt `CloseToTray`.
- **Đóng gói (`packaging/`):** Script tạo bản **Portable** và **Per-User Installer/Uninstaller** `win-x64` self-contained (xác thực thư mục an toàn & `.snapspace-install-manifest.json`, tắt ứng dụng qua `--shutdown-running` khi nâng cấp/gỡ bỏ, giữ nguyên dữ liệu cấu hình người dùng).
- **CI/CD (`.github/workflows/windows-ci.yml`):** Tự động chạy restore, build Debug/Release (`-warnaserror`), kiểm thử tất định tách riêng `Category=InteractiveDesktop`, kiểm tra lỗ hổng NuGet và lưu log xác minh.

## Kết quả kiểm thử mới nhất (S09)
- `Debug` & `Release` builds: `0` cảnh báo, `0` lỗi (`-warnaserror`).
- Kiểm thử tự động tất định (`-notrait "Category=InteractiveDesktop"`): **89/89 PASS** (`61` Core + `28` Windows) ở cả `Debug` và `Release`.
- Kiểm thử tương tác Win32 cục bộ (`-trait "Category=InteractiveDesktop"`): **1/1 PASS** trên phiên Windows tương tác.
- Bảo mật phụ thuộc (`dotnet list package --vulnerable --include-transitive`): **0** gói có lỗ hổng.

## Hạng mục nghiệm thu thủ công còn lại cho chủ dự án
1. Kiểm chứng đa màn hình khác DPI trên phần cứng thực (`W11`, `Q07`).
2. Kiểm chứng khởi động cùng Windows sau khi đăng nhập lại thực tế (`I07`).
3. Nghiệm thu sử dụng thực tế hằng ngày (`R08`) và ký số Authenticode nếu phát hành rộng rãi (bản hiện tại là **Unsigned**).
