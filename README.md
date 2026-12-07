# SnapSpace v1.0

**SnapSpace** là tiện ích desktop nhẹ cho Windows 11 x64 giúp sắp xếp các cửa sổ ứng dụng vào bố cục có khoảng cách nhìn thấy giữa các cửa sổ (`InnerGapDip = 12`) và mép vùng làm việc (`OuterGapDip = 14`), bảo toàn **Windows Snap** gốc và chạy ở quyền người dùng thông thường (`asInvoker`).

## Tính năng chính
- **9 bố cục dựng sẵn:** `67:33` (mặc định), `50:50`, `33:67`, `Ba cột`, `Một lớn, hai nhỏ`, `Bốn cửa sổ`, `Trên / Dưới`, `Toàn vùng có viền`, `Căn giữa`.
- **Bố cục tùy chỉnh (1–8 vùng):** Tạo, nhân bản, chỉnh sửa và xóa preset tùy chỉnh (`60:40`, `75:25`, lưới, căn giữa), ghi nhớ bố cục theo từng màn hình.
- **Đặt cửa sổ chính xác (`Win32/DWM/PerMonitorV2`):** Bù viền vô hình theo từng cạnh DWM, hỗ trợ đa màn hình & tọa độ âm, bảo toàn focus/Z-order, và **Hoàn tác** theo giao dịch.
- **Tương tác nhanh:**
  - `Ctrl+Alt+Space`: Mở `Quick Layout` popup
  - `Ctrl+Alt+Z`: Hoàn tác lần sắp xếp gần nhất
  - `Ctrl+Alt+Left / Right`: Đưa cửa sổ đang hoạt động vào vùng trái / phải
  - `Shift + kéo cửa sổ`: Hiện overlay vùng để thả vào vị trí (kéo bình thường giữ nguyên Windows Snap)
- **Tích hợp hệ thống:** Khay hệ thống, thu nhỏ vào khay khi đóng, `Khởi động cùng Windows` (`HKCU`), lưu cấu hình nguyên tử offline tại `%LOCALAPPDATA%\SnapSpace\settings.json`, hiệu ứng chuyển tiếp 120–180ms tôn trọng cài đặt giảm chuyển động của Windows.

## Build, kiểm thử & đóng gói (cho nhà phát triển)
Yêu cầu Windows 11 x64 và .NET 10 SDK (`Microsoft.WindowsDesktop.App`). Chạy tại thư mục gốc repository:

```powershell
dotnet restore SnapSpace.slnx
dotnet build SnapSpace.slnx -c Debug --no-restore
dotnet test --solution SnapSpace.slnx -c Debug --no-build
dotnet build SnapSpace.slnx -c Release --no-restore
dotnet test --solution SnapSpace.slnx -c Release --no-build

# Đóng gói bản self-contained win-x64 (Portable & Installer) vào dist/
.\packaging\build-release.ps1
```

Xem [Hướng dẫn sử dụng](docs/USER_GUIDE.md), [Ghi chú phát hành v1.0](docs/RELEASE_NOTES_v1.0.md), [Kiến trúc](docs/ARCHITECTURE.md) và [Trạng thái dự án](docs/PROJECT_STATUS.md).
