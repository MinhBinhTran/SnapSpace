# Trạng thái dự án SnapSpace

Tài liệu này tổng hợp trạng thái hiện tại của dự án từ các bàn giao đã xác minh, loại bỏ hoàn toàn thông tin cá nhân và chẩn đoán riêng theo máy để phục vụ cộng tác qua GitHub.

## 1. Kết quả nghiệm thu Session 01–08 (SnapSpace v1.0)
- **S01 (Project Foundation & S01.1 Bugfix):** PASS.
- **S02 (Core Window Engine):** PASS.
- **S03 (Layout Engine):** PASS.
- **S04 (User Interface):** PASS.
- **S05 (Quick Snap Interaction):** PASS.
- **S06 (System Integration):** PASS.
- **S07 (Custom Layout & Presets):** PASS.
- **S08 (Final Acceptance & Release v1.0):** PASS ([docs/sessions/S08_RELEASE_CHECKLIST.md](sessions/S08_RELEASE_CHECKLIST.md), [docs/RELEASE_NOTES_v1.0.md](RELEASE_NOTES_v1.0.md)).
  - `Debug` & `Release`: `0` warnings, `0` errors, `70/70` test đạt.
  - Đóng gói `win-x64` self-contained (`build-release.ps1`), kiểm chứng cài đặt sạch -> chạy độc lập -> nâng cấp giữ cấu hình -> gỡ cài đặt sạch.
  - Hiệu năng đo thực tế: Startup median `729 ms` (max `778 ms`), Idle CPU `0.009%`, Private RAM `99.82 MB`, Working Set `169.67 MB`.
  - Bảo mật: `0` lỗ hổng NuGet; `.github/CODEOWNERS` không thay đổi.

## 2. Hạng mục còn chờ xác nhận thủ công (`PENDING`)
- **Đa màn hình khác DPI trên phần cứng thực (`W11`, `Q07`):** Chưa có phần cứng 2 màn hình trên máy phát triển; logic đã kiểm chứng qua unit tests.
- **Khởi động cùng Windows sau đăng nhập lại (`I07`):** Chờ kiểm chứng thủ công trên phiên đăng nhập thực tế.
- **Nghiệm thu sử dụng thực tế (`R08`):** Chờ chủ dự án trải nghiệm bản v1.0.

## 3. Tệp phát hành
- Chạy `.\packaging\build-release.ps1` để tạo `dist/SnapSpace-1.0.0-win-x64-portable.zip`, `dist/SnapSpace-1.0.0-win-x64-installer.zip` và `dist/SHA256SUMS.txt` (trạng thái **Unsigned**).
