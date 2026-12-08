# Trạng thái dự án SnapSpace

Tài liệu này tổng hợp trạng thái hiện tại của dự án từ các bàn giao đã xác minh, loại bỏ hoàn toàn thông tin cá nhân và chẩn đoán riêng theo máy để phục vụ cộng tác qua GitHub.

## 1. Kết quả nghiệm thu Session 01–11 (SnapSpace v1.0.0 Release Candidate)
- **S01–S08:** PASS ([docs/sessions/S08_RELEASE_CHECKLIST.md](sessions/S08_RELEASE_CHECKLIST.md), [docs/RELEASE_NOTES_v1.0.md](RELEASE_NOTES_v1.0.md)).
- **S09 & S09.1:** PASS ổn định hóa, Windows CI, sửa lỗi `ScrollViewer` và hoạt ảnh thích ứng tần số quét cao (`120 Hz`).
- **S10 (Adaptive Display Profiles):** PASS nhận diện cấu trúc màn hình (`LaptopOnly`, `ExternalOnly`, `Extended`, `Duplicated`, `MultiMonitor`), định danh ổn định, lưu hồ sơ độc lập và `DisplayChangeCoordinator`.
- **S11 (Final Studio Redesign, Tray-Only Runtime & Audit Hardening):** PASS
  - Tách `SnapSpaceRuntime` + `NativeRuntimeHost` khỏi `MainWindow`: khởi động `--minimized` không tạo `MainWindow`; đóng cửa sổ với `CloseToTray` đóng và giải phóng cây giao diện WPF thật sự; phím tắt, Shift-drag và Undo hoạt động ở chế độ tray-only.
  - Giao diện **SnapSpace Studio** (sidebar, live workspace canvas đa màn hình, right inspector, bottom layout dock, footer status) cùng 2 bảng màu **Blue Steel** và **Cyan Graphite** (Dark/Light/System), loại bỏ hoàn toàn màu tím `#849BFF`.
  - Khắc phục các hạng mục kiểm toán **H01–H07**: quyền sở hữu thư mục cài đặt & manifest `ownedFiles` schema v2 (`install.ps1` / `uninstall.ps1` / `Uninstall-SnapSpace.cmd`), reset gán vùng khi mở lại `QuickLayoutWindow`, bảo toàn lịch sử `UndoLastAsync` khi gặp lỗi trước/giữa vòng lặp, resolver ngữ cảnh đặt cửa sổ độc lập theo màn hình đích (`ResolveEffectiveContext`), ghim `ManualProfileId` ngay khi tắt auto-switch và chống callback cũ bằng generation counter trong `DisplayChangeCoordinator`.
  - `Debug` & `Release` (`-warnaserror`): `0` warnings, `0` errors.
  - Kiểm thử tất định (`-notrait "Category=InteractiveDesktop"`): **122/122 PASS** (`66` Core + `56` Windows) ở cả `Debug` và `Release`.
  - Kiểm thử Win32 tương tác (`Category=InteractiveDesktop`): **1/1 PASS** (`123/123` tổng cục bộ).
  - Bảo mật: **0** gói NuGet có lỗ hổng.

## 2. Hạng mục còn chờ xác nhận thủ công của chủ dự án (`PENDING`)
- **Trực quan Studio & 2 bảng màu:** Kiểm tra thực tế **Blue Steel** và **Cyan Graphite** ở chế độ Tối / Sáng trên màn hình thật.
- **Chế độ Tray-Only & Khởi động cùng Windows (`I07`, `R08`):** Đóng về khay hệ thống, kiểm tra Task Manager, thao tác Quick Layout / Shift-drag / Undo khi đóng cửa sổ chính, thoát hoàn toàn và khởi động lại sau đăng nhập.
- **Chuyển đổi màn hình vật lý thực tế (S10) & 120 Hz (`W11`, `Q07`):** Laptop Only (`120 Hz`) ↔ External Only ↔ Dual Extended ↔ Duplicate (`Win+P`), đóng/mở nắp laptop, sleep/wake và hoạt ảnh 4 cửa sổ ở `120 Hz`.
- **Cấp phép & Ký số (`H08`):** Quyết định bổ sung tệp `LICENSE` (ví dụ MIT) và ký số Authenticode trước khi phát hành Stable Release.

## 3. Tệp phát hành (Release Candidate — Unsigned)
- Chạy `powershell -NoProfile -ExecutionPolicy Bypass -File .\packaging\build-release.ps1` để tạo `dist/SnapSpace-1.0.0-win-x64-portable.zip`, `dist/SnapSpace-1.0.0-win-x64-installer.zip` và `dist/SHA256SUMS.txt`.
