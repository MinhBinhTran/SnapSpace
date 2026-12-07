# Trạng thái dự án SnapSpace

Tài liệu này tổng hợp trạng thái hiện tại của dự án từ các bàn giao đã xác minh, loại bỏ hoàn toàn thông tin cá nhân và chẩn đoán riêng theo máy để phục vụ cộng tác qua GitHub.

## 1. Kết quả nghiệm thu Session 01–06
- **S01–S05:** PASS (`60/60` test PASS).
- **S06 (System Integration — Gate A/B/C):** PASS ([docs/sessions/S06_DESIGN.md](sessions/S06_DESIGN.md)).
  - Triển khai `AppSettings`, `SettingsStore` (lưu nguyên tử `.tmp` + `.bak`, bảo toàn schema cao hơn, khôi phục JSON hỏng), `StartupRegistrationService` (`HKCU\...\Run` qua `IStartupRegistryBackend`), `SingleInstance` activation signaling, `TrayIconService` (`Shell_NotifyIconW`), và animation giới hạn `120–180ms` tôn trọng `SPI_GETCLIENTAREAANIMATION`.
  - Sửa lỗi `OnClosing` -> `Close()` trong `MainWindow.xaml.cs` khi thoát chủ động.
  - `Debug` & `Release`: 0 warnings, 0 errors, `65/65` test đạt (`I01–I06`, `I08–I09` PASS; `I07` đăng nhập lại Windows thực tế ghi `PENDING`). Smoke test Release đạt (`ExitCode=0`, `SettingsSaved=True`).

## 2. Vấn đề đã biết / hoãn xử lý
- **Kiểm thử phần cứng đa màn hình mixed-DPI (`W11`, `Q07`):** Đang `PENDING` trên phần cứng thực do môi trường kiểm thử hiện tại chỉ có 1 màn hình.
- **Kiểm thử khởi động lại phiên đăng nhập Windows (`I07`):** Ghi `PENDING` để người dùng xác nhận thủ công trên máy thực nếu bật `Khởi động cùng Windows`.
- **NuGet audit offline (`NU1900`):** Giữ nguyên cấu hình NuGet chuẩn.

## 3. Các phiên đang chờ (Pending Sessions)
Theo [ROADMAP.md](ROADMAP.md):
- **S07 · Custom Layout & Presets** *(Tiếp theo — bắt đầu từ Gate A)*
- **S08 · Final Acceptance & Release**

## 4. Yêu cầu nghiệm thu và ủy quyền hiện tại
- Chủ dự án đã phê duyệt **ủy quyền phát triển tự chủ từ S02 đến S08** (`Gate A → Gate B → Gate C`, commit, push nhánh tính năng, mở và merge Pull Request vào `main` sau khi kiểm chứng đạt, chỉ dừng xin ý kiến khi gặp điểm nghẽn, thay đổi kiến trúc/yêu cầu lớn hoặc hạng mục thủ công không thể tự thực hiện).
- Bước phát triển kế tiếp là **Session 07 — Custom Layout & Presets**.
