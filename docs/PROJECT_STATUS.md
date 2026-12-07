# Trạng thái dự án SnapSpace

Tài liệu này tổng hợp trạng thái hiện tại của dự án từ các bàn giao đã xác minh, loại bỏ hoàn toàn thông tin cá nhân và chẩn đoán riêng theo máy để phục vụ cộng tác qua GitHub.

## 1. Kết quả nghiệm thu Session 01–10 (SnapSpace v1.0 Release Candidate)
- **S01–S08:** PASS ([docs/sessions/S08_RELEASE_CHECKLIST.md](sessions/S08_RELEASE_CHECKLIST.md), [docs/RELEASE_NOTES_v1.0.md](RELEASE_NOTES_v1.0.md)).
- **S09 (Independent Audit Remediation & Stabilization):** PASS các hạng mục P1/P2 có thể kiểm chứng tự động và E2E đóng gói; đã bổ sung `.github/workflows/windows-ci.yml`. *(Lưu ý: S09.2 chưa thực hiện trên `main`.)*
- **S09.1 (Performance, Animation & Scrolling Bugfix + High Refresh Rate Amendment):** PASS sửa lỗi thanh cuộn chính, tối ưu Shift-drag và hoạt ảnh thích ứng tần số quét cao.
- **S10 (Adaptive Display Profiles):** PASS các kiểm thử tự động và kiểm tra đọc thông tin màn hình Win32.
  - Nhận diện tự động cấu trúc màn hình (`LaptopOnly`, `ExternalOnly`, `Extended`, `Duplicated`, `MultiMonitor`), định danh ổn định qua EDID/DevicePath, lưu hồ sơ & tùy chọn độc lập theo từng màn hình (Schema v2 di chuyển không phá hủy từ v1, không lưu HWND).
  - Gộp sự kiện `WM_DISPLAYCHANGE`, `WM_DPICHANGED`, `WM_POWERBROADCAST`, `WM_DEVICECHANGE`, `WM_SETTINGCHANGE` (`SPI_SETWORKAREA`) qua `DisplayChangeCoordinator`; hủy tác vụ đang chạy an toàn; chuyển hồ sơ không tự ý di chuyển cửa sổ ứng dụng.
  - Hỗ trợ nhịp hoạt ảnh độc lập theo từng màn hình khi đa màn hình khác tần số quét.
  - `Debug` & `Release` (`-warnaserror`): `0` warnings, `0` errors.
  - Kiểm thử tất định (`-notrait "Category=InteractiveDesktop"`): `114/114` PASS (`66` Core + `48` Windows) ở cả `Debug` và `Release`.
  - Kiểm thử Win32 tương tác (`Category=InteractiveDesktop`): `1/1` PASS (`115/115` tổng cục bộ).
  - Bảo mật: `0` lỗ hổng NuGet; `.github/CODEOWNERS` và quyền nhánh không thay đổi.

## 2. Hạng mục còn chờ xác nhận thủ công (`PENDING`)
- **Chuyển đổi màn hình vật lý thực tế (S10):** Laptop Only (`120 Hz`) ↔ External Only ↔ Dual Extended ↔ Duplicate (`Win+P`), đóng/mở nắp laptop, sleep/wake trên máy chủ dự án.
- **Nghiệm thu trực quan tại 120 Hz & đa màn hình khác DPI / khác tần số quét (`W11`, `Q07`):** Chờ kiểm chứng trên phần cứng thực tế của chủ dự án.
- **Khởi động cùng Windows sau đăng nhập lại (`I07`) & Sử dụng thực tế (`R08`):** Chờ chủ dự án trải nghiệm và ký duyệt trước khi xuất bản bản ổn định chính thức.

## 3. Tệp phát hành (Release Candidate)
- Chạy `.\packaging\build-release.ps1` để tạo `dist/SnapSpace-1.0.0-win-x64-portable.zip`, `dist/SnapSpace-1.0.0-win-x64-installer.zip` và `dist/SHA256SUMS.txt` (trạng thái **Unsigned**, chưa phát hành stable release).
