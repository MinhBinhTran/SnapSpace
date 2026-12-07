# Trạng thái dự án SnapSpace

Tài liệu này tổng hợp trạng thái hiện tại của dự án từ các bàn giao đã xác minh, loại bỏ hoàn toàn thông tin cá nhân và chẩn đoán riêng theo máy để phục vụ cộng tác qua GitHub.

## 1. Kết quả nghiệm thu Session 01–09 (SnapSpace v1.0 Release Candidate)
- **S01 (Project Foundation & S01.1 Bugfix):** PASS.
- **S02 (Core Window Engine):** PASS.
- **S03 (Layout Engine):** PASS.
- **S04 (User Interface):** PASS.
- **S05 (Quick Snap Interaction):** PASS.
- **S06 (System Integration):** PASS.
- **S07 (Custom Layout & Presets):** PASS.
- **S08 (Final Acceptance & Release v1.0):** PASS ([docs/sessions/S08_RELEASE_CHECKLIST.md](sessions/S08_RELEASE_CHECKLIST.md), [docs/RELEASE_NOTES_v1.0.md](RELEASE_NOTES_v1.0.md)).
- **S09 (Independent Audit Remediation & Stabilization):** PASS các hạng mục P1/P2 có thể kiểm chứng tự động và E2E đóng gói.
  - `Debug` & `Release` (`-warnaserror`): `0` warnings, `0` errors.
  - Kiểm thử tất định (`-notrait "Category=InteractiveDesktop"`): `89/89` PASS (`61` Core + `28` Windows) ở cả `Debug` và `Release`.
  - Kiểm thử Win32 tương tác (`Category=InteractiveDesktop`): `1/1` PASS trên phiên desktop tương tác.
  - CI/CD: Đã bổ sung `.github/workflows/windows-ci.yml` trên `windows-latest` (.NET 10, Debug/Release, deterministic tests, NuGet audit, artifact logs).
  - Đóng gói `win-x64` self-contained (`build-release.ps1`): đã kiểm chứng từ chối thư mục không hợp lệ / gốc ổ đĩa, cài đặt có manifest, `--shutdown-running` thoát sạch không ghost process, nâng cấp và gỡ cài đặt giữ cấu hình người dùng.
  - Bảo mật: `0` lỗ hổng NuGet; `.github/CODEOWNERS` và quyền nhánh không thay đổi.

## 2. Hạng mục còn chờ xác nhận thủ công (`PENDING`)
- **Đa màn hình khác DPI trên phần cứng thực (`W11`, `Q07`):** Chưa có phần cứng 2 màn hình khác DPI trong môi trường kiểm thử; logic đã kiểm chứng qua unit tests.
- **Khởi động cùng Windows sau đăng nhập lại (`I07`):** Chờ kiểm chứng thủ công trên phiên đăng nhập thực tế.
- **Nghiệm thu sử dụng thực tế (`R08`):** Chờ chủ dự án trải nghiệm và ký duyệt trước khi xuất bản bản ổn định chính thức.

## 3. Tệp phát hành (Release Candidate)
- Chạy `.\packaging\build-release.ps1` để tạo `dist/SnapSpace-1.0.0-win-x64-portable.zip`, `dist/SnapSpace-1.0.0-win-x64-installer.zip` và `dist/SHA256SUMS.txt` (trạng thái **Unsigned**, chưa phát hành stable release).
