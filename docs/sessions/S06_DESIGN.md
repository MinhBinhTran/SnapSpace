# Session 06 — Thiết kế kỹ thuật System Integration (Gate A)

## 1. Mục tiêu
Hoàn thiện tích hợp hệ thống Windows 11 cho sử dụng hằng ngày:
1. Lưu/nạp cấu hình nguyên tử offline tại `%LOCALAPPDATA%\SnapSpace\settings.json`.
2. Biểu tượng khay hệ thống (`Shell_NotifyIconW`) với menu đầy đủ, thu nhỏ vào khay khi đóng, thoát hẳn giải phóng tài nguyên.
3. Kích hoạt lại cửa sổ chính từ khay hệ thống khi mở instance thứ hai (`SingleInstance` activation event).
4. Đăng ký khởi động cùng Windows (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, đường dẫn có dấu ngoặc kép + `--minimized`).
5. Hiệu ứng chuyển tiếp giới hạn thời gian (`120–180ms`), tôn trọng cài đặt giảm chuyển động của Windows (`SPI_GETCLIENTAREAANIMATION`), không làm sai lệch Undo snapshot.

## 2. Thiết kế thành phần
- **`SnapSpace.Core/Settings/AppSettings.cs`:** `SchemaVersion = 1`, toàn bộ mặc định chuẩn (`Dark`, `14/12`, `split-67`, `CloseToTray = true`, `EnableAnimations = true`, `AnimationDurationMs = 150`, `Hotkeys`, `PreferredLayoutByMonitor`, `CustomLayouts` DTO sẵn cho S07), kèm `ValidateAndNormalize()`.
- **`SnapSpace.Windows/Storage/SettingsStore.cs`:** Ghi nguyên tử qua `settings.json.tmp` + `Flush(flushToDisk: true)` + `File.Replace(..., settings.json.bak)`. Bảo toàn bản sao lỗi nếu JSON hỏng, khôi phục `.bak` nếu có, không ghi đè file có `SchemaVersion > CurrentSchemaVersion`, và serialize bằng `SemaphoreSlim(1, 1)`.
- **`SnapSpace.Windows/System/StartupRegistrationService.cs`:** Trừu tượng hóa `IStartupRegistryBackend` + `WindowsStartupRegistryBackend` (`HKCU\...\Run`, value `"SnapSpace"`). Chỉ thao tác registry thật khi người dùng chủ động bật/tắt tùy chọn trong UI.
- **`SnapSpace.Windows/SingleInstance.cs`:** Bổ sung `EventWaitHandle` (`Local\{appId}.{userSid}.Activate`) để tiến trình thứ hai báo hiệu mở lại cửa sổ chính trước khi thoát.
- **`SnapSpace.Windows/Engine/WindowPlacementService.cs`:** Bổ sung nội suy ease-out giới hạn (`120–180ms`, hủy ngay khi cancelled hoặc `SPI_GETCLIENTAREAANIMATION == false`), chụp `WINDOWPLACEMENT` một lần duy nhất trước frame 0 và luôn kết thúc bằng `SetWindowPos` + kiểm tra DWM chính xác.
- **`SnapSpace.App/SystemTray/TrayIconService.cs`:** Thuần Win32 `Shell_NotifyIconW` + `CreatePopupMenu`/`TrackPopupMenuEx`, dọn sạch `NIM_DELETE` và `DestroyIcon` khi thoát.
