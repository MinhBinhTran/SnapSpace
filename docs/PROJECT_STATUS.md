# Trạng thái dự án SnapSpace

Tài liệu này tổng hợp trạng thái hiện tại của dự án từ các bàn giao đã xác minh, loại bỏ hoàn toàn thông tin cá nhân và chẩn đoán riêng theo máy để phục vụ cộng tác qua GitHub.

## 1. Kết quả nghiệm thu Session 01–09.1 (SnapSpace v1.0 Release Candidate)
- **S01–S08:** PASS ([docs/sessions/S08_RELEASE_CHECKLIST.md](sessions/S08_RELEASE_CHECKLIST.md), [docs/RELEASE_NOTES_v1.0.md](RELEASE_NOTES_v1.0.md)).
- **S09 (Independent Audit Remediation & Stabilization):** PASS các hạng mục P1/P2 có thể kiểm chứng tự động và E2E đóng gói; đã bổ sung `.github/workflows/windows-ci.yml`.
- **S09.1 (Performance, Animation & Scrolling Bugfix + High Refresh Rate Amendment):** PASS các kiểm thử tự động & đo kiểm hiệu năng.
  - Sửa triệt để lỗi thanh cuộn chính do `ScrollViewer` lồng trong `ListBox` thư viện bố cục; bổ sung style `ScrollBar` theo theme, `WrapPanel` cho kích thước cửa sổ nhỏ, đóng băng brush và tối ưu `LayoutPreviewControl`.
  - Hoạt ảnh đặt cửa sổ thích ứng tần số quét màn hình (`QueryDisplayConfig`/`EnumDisplaySettingsExW`, `Stopwatch` + `CREATE_WAITABLE_TIMER_HIGH_RESOLUTION`, đồng bộ theo lô qua `DeferWindowPos` với cơ chế bỏ qua khung trễ hạn và fallback an toàn).
  - Tối ưu chuyển tiếp thả chuột Shift-drag (khử trùng lặp overlay, poll `16 ms`, cache bố cục theo phiên kéo, đặt ngay khi thả chuột).
  - `Debug` & `Release` (`-warnaserror`): `0` warnings, `0` errors.
  - Kiểm thử tất định (`-notrait "Category=InteractiveDesktop"`): `104/104` PASS (`61` Core + `43` Windows) ở cả `Debug` và `Release`.
  - Kiểm thử Win32 tương tác (`Category=InteractiveDesktop`): `1/1` PASS trên phiên desktop tương tác (`105/105` tổng cục bộ).
  - Bảo mật: `0` lỗ hổng NuGet; `.github/CODEOWNERS` và quyền nhánh không thay đổi.

## 2. Hạng mục còn chờ xác nhận thủ công (`PENDING`)
- **Nghiệm thu trực quan tại 120 Hz trên phần cứng chủ dự án (`PENDING`):** Đã xác minh nhịp native trên phần cứng kiểm thử `165 Hz`, chờ chủ dự án nghiệm thu cảm giác mượt thực tế tại `120 Hz`.
- **Đa màn hình khác DPI / khác tần số quét trên phần cứng thực (`W11`, `Q07`):** Chưa có phần cứng đa màn hình trong môi trường kiểm thử; logic đã kiểm chứng qua unit tests.
- **Khởi động cùng Windows sau đăng nhập lại (`I07`):** Chờ kiểm chứng thủ công trên phiên đăng nhập thực tế.
- **Nghiệm thu sử dụng thực tế (`R08`):** Chờ chủ dự án trải nghiệm và ký duyệt trước khi xuất bản bản ổn định chính thức.

## 3. Tệp phát hành (Release Candidate)
- Chạy `.\packaging\build-release.ps1` để tạo `dist/SnapSpace-1.0.0-win-x64-portable.zip`, `dist/SnapSpace-1.0.0-win-x64-installer.zip` và `dist/SHA256SUMS.txt` (trạng thái **Unsigned**, chưa phát hành stable release).
