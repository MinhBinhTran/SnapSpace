# Bàn giao dự án SnapSpace

**Trạng thái hiện tại:** Đã hoàn tất **S01–S08**, **S09** và **S09.1 (Khắc phục Hiệu năng, Hoạt ảnh Tần số quét cao & Thanh cuộn)** cho **SnapSpace v1.0.0** (`win-x64` self-contained, **Release Candidate — Unsigned**, chưa phát hành stable release công khai cho tới khi chủ dự án hoàn tất nghiệm thu thực tế).

## Tóm tắt nền tảng & tính năng v1.0 (sau S09.1)
- **`SnapSpace.Core` (`net10.0`):** Hình học vật lý có dấu, bù viền DWM, quy đổi DPI, `MonitorInfo.RefreshRateHz`, `LayoutEngine` (9 bố cục dựng sẵn), `LayoutPresetManager` (14 mẫu tùy chỉnh 1–8 vùng, `LayoutPresetEditorSession` bảo toàn hình học khi sửa/đổi tên), `HotkeyModels`, `DragSessionStateMachine` (mixed-DPI tolerance & `EndWithFinalSample`) và `AppSettings`.
- **`SnapSpace.Windows` (`net10.0-windows`):** `SingleInstance` (hỗ trợ `--shutdown-running`), `Win32WindowPlatform` (tra cứu tần số quét màn hình có cache qua `QueryDisplayConfig`/`EnumDisplaySettingsExW`, `VerifyWindowIdentity`, `TrySetWindowPosBatch` qua `DeferWindowPos`), `HighResolutionAnimationPacer` (`Stopwatch` + `CREATE_WAITABLE_TIMER_HIGH_RESOLUTION`), `WindowPlacementService` (hoạt ảnh đồng bộ theo lô thích ứng 60–165+ Hz trong `120–180 ms`, bỏ qua khung trễ hạn, hạ nhịp/fallback an toàn, bảo toàn Undo snapshot), `DragMoveMonitorService` (khử trùng lặp overlay, poll `16 ms`, đặt ngay khi thả chuột), `GlobalHotkeyService`, `ForegroundSnapService`, `SettingsStore` và `StartupRegistrationService`.
- **`SnapSpace.App` (`net10.0-windows`, WPF):** Giao diện `Bố cục` / `Cài đặt` (sửa triệt để lỗi lồng `ScrollViewer` ở `ListBox`, thêm style `ScrollBar` theo theme, đóng băng brush Dark/Light, cache tài nguyên `LayoutPreviewControl`, tối ưu chuyển tab & cửa sổ nhỏ `420×340`), `ThemeManager`, `CustomLayoutEditorWindow`, `QuickLayoutWindow`, `ZoneOverlayWindow` (cache bounds/layout/zone) và `TrayIconService`.
- **Đóng gói (`packaging/`) & CI/CD (`.github/workflows/windows-ci.yml`):** Tự động restore, build Debug/Release (`-warnaserror`), kiểm thử tất định tách riêng `Category=InteractiveDesktop`, kiểm tra lỗ hổng NuGet và lưu log xác minh.

## Kết quả kiểm thử mới nhất (S09.1)
- `Debug` & `Release` builds: `0` cảnh báo, `0` lỗi (`-warnaserror`).
- Kiểm thử tự động tất định (`-notrait "Category=InteractiveDesktop"`): **104/104 PASS** (`61` Core + `43` Windows) ở cả `Debug` và `Release`.
- Kiểm thử tương tác Win32 cục bộ (`-trait "Category=InteractiveDesktop"`): **1/1 PASS** (`105/105` tổng cục bộ).
- Bảo mật phụ thuộc (`dotnet list package --vulnerable --include-transitive`): **0** gói có lỗ hổng.

## Hạng mục nghiệm thu thủ công còn lại cho chủ dự án
1. Nghiệm thu trực quan hoạt ảnh & Shift-drag ở tần số quét **120 Hz** trên laptop vật lý của chủ dự án (`PENDING`).
2. Kiểm chứng đa màn hình khác DPI / khác tần số quét trên phần cứng thực (`W11`, `Q07`).
3. Kiểm chứng khởi động cùng Windows sau khi đăng nhập lại thực tế (`I07`) và sử dụng hằng ngày (`R08`); ký số Authenticode nếu phát hành rộng rãi (bản hiện tại là **Unsigned**).
