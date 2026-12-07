# Session 08 — Danh sách kiểm tra phát hành SnapSpace v1.0 (Gate A)

## 1. Phạm vi v1.0
- 9 bố cục dựng sẵn (`50:50`, `67:33`, `33:67`, `Ba cột`, `Một lớn, hai nhỏ`, `Bốn cửa sổ`, `Trên / Dưới`, `Toàn vùng có viền`, `Căn giữa`).
- Bố cục tùy chỉnh (tạo, nhân bản, sửa, xóa, 1–8 vùng, lưu bền vững, ưu tiên theo màn hình).
- Engine đặt cửa sổ Win32/DWM/DPI có bù viền từng cạnh, hiệu chỉnh DPI chéo màn hình, bảo toàn focus/Z-order và Undo theo giao dịch.
- Tương tác nhanh (`Ctrl+Alt+Space`, `Ctrl+Alt+Z`, `Ctrl+Alt+Left/Right`, `Shift + drag` zone overlay), giữ nguyên **Windows Snap** gốc.
- Tích hợp hệ thống: khay hệ thống (`Shell_NotifyIconW`), `Start with Windows` (HKCU Run `asInvoker`), lưu cấu hình nguyên tử (`%LOCALAPPDATA%\SnapSpace\settings.json`), hiệu ứng chuyển tiếp 120–180ms tôn trọng reduce-motion.

## 2. Chiến lược đóng gói (`win-x64`, Self-Contained)
- **Mục tiêu:** Chạy offline hoàn toàn trên máy Windows 11 x64 sạch không yêu cầu cài sẵn `.NET 10 Desktop Runtime` và không yêu cầu quyền quản trị (`asInvoker`).
- **Định dạng phát hành trong `dist/` (ignored bởi Git):**
  1. `SnapSpace-1.0.0-win-x64-portable.zip`: Chạy trực tiếp `SnapSpace.App.exe` + tài liệu hướng dẫn.
  2. `SnapSpace-1.0.0-win-x64-installer.zip`: Chứa `Install-SnapSpace.cmd`, `Uninstall-SnapSpace.cmd`, `install.ps1`, `uninstall.ps1`, bộ ứng dụng self-contained và tài liệu; cài vào `%LOCALAPPDATA%\Programs\SnapSpace`, tạo shortcut Start Menu và đăng ký mục gỡ cài đặt trong Windows Installed Apps (`HKCU\...\Uninstall\SnapSpace`).
  3. `SHA256SUMS.txt`: Bảng kiểm toàn vẹn SHA-256 cho mọi tệp phát hành.
- **Trạng thái ký số:** **Unsigned** (chưa có chứng thư Authenticode thương mại).
