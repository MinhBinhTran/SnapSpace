# Bàn giao dự án SnapSpace

**Trạng thái hiện tại:** Đã hoàn tất **S01–S08**, **S09**, **S09.1** và **S10 (Adaptive Display Profiles)** cho **SnapSpace v1.0.0** (`win-x64` self-contained, **Release Candidate — Unsigned**, chưa phát hành stable release công khai cho tới khi chủ dự án hoàn tất nghiệm thu thực tế; **S09.2** chưa được thực hiện trên `main`).

## Tóm tắt nền tảng & tính năng v1.0 (sau S10)
- **`SnapSpace.Core` (`net10.0`):** Hình học vật lý có dấu, bù viền DWM, quy đổi DPI, `MonitorInfo` mở rộng (`StableId`, `FriendlyName`, `ConnectorKind`, `Orientation`, `RefreshRateHz`, `IsDuplicated`), `DisplayTopologyDetector`, `DisplayProfileManager` (hồ sơ độc lập theo cấu hình màn hình & từng màn hình), `AdaptiveAnimationPolicy`, `LayoutEngine` (9 bố cục dựng sẵn), `LayoutPresetManager` (14 mẫu tùy chỉnh 1–8 vùng), `HotkeyModels`, `DragSessionStateMachine` và `AppSettings` (Schema v2 di chuyển an toàn từ v1, không lưu HWND).
- **`SnapSpace.Windows` (`net10.0-windows`):** `SingleInstance`, `Win32WindowPlatform` (tra cứu `QueryDisplayConfig` / `EnumDisplaySettingsExW` chỉ đọc), `DisplayChangeCoordinator` (gộp sự kiện màn hình/nguồn/DPI không polling nền), `HighResolutionAnimationPacer`, `WindowPlacementService` (hoạt ảnh đồng bộ đa tần số quét độc lập theo từng màn hình, bảo toàn Undo snapshot), `DragMoveMonitorService`, `GlobalHotkeyService`, `ForegroundSnapService`, `SettingsStore` và `StartupRegistrationService`.
- **`SnapSpace.App` (`net10.0-windows`, WPF):** Giao diện `Bố cục` / `Cài đặt` (bộ chọn hồ sơ màn hình, tùy chọn tự động chuyển hồ sơ & thông báo khay hệ thống, sửa triệt để `ScrollViewer`, tối ưu `LayoutPreviewControl` và brush theme), `ThemeManager`, `CustomLayoutEditorWindow`, `QuickLayoutWindow`, `ZoneOverlayWindow` và `TrayIconService`. Chuyển hồ sơ không tự ý di chuyển cửa sổ ứng dụng đang mở.
- **CI/CD (`.github/workflows/windows-ci.yml`):** Tự động restore, build Debug/Release (`-warnaserror`), kiểm thử tất định tách riêng `Category=InteractiveDesktop`, kiểm tra lỗ hổng NuGet và lưu log xác minh.

## Kết quả kiểm thử mới nhất (S10)
- `Debug` & `Release` builds: `0` cảnh báo, `0` lỗi (`-warnaserror`).
- Kiểm thử tự động tất định (`-notrait "Category=InteractiveDesktop"`): **114/114 PASS** (`66` Core + `48` Windows) ở cả `Debug` và `Release`.
- Kiểm thử tương tác Win32 cục bộ (`-trait "Category=InteractiveDesktop"`): **1/1 PASS** (`115/115` tổng cục bộ).
- Bảo mật phụ thuộc (`dotnet list package --vulnerable --include-transitive`): **0** gói có lỗ hổng.

## Hạng mục nghiệm thu thủ công còn lại cho chủ dự án
1. Kiểm chứng chuyển đổi phần cứng thực tế: **Laptop Only (`120 Hz`)** ↔ **External Only** ↔ **Dual Display (Extended)** ↔ **Duplicate (`Win+P`)**, đóng/mở nắp laptop, sleep/wake và kết nối lại.
2. Nghiệm thu trực quan hoạt ảnh & Shift-drag ở tần số quét **120 Hz** và cấu hình đa màn hình khác DPI / khác tần số quét (`W11`, `Q07`).
3. Kiểm chứng khởi động cùng Windows (`I07`), sử dụng hằng ngày (`R08`) và hoàn tất S09.2 / ký số Authenticode trước khi phát hành Stable Release.
