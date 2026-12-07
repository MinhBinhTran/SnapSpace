# SnapSpace v1.0 — Ghi chú phát hành

- **Phiên bản:** `1.0.0` (`win-x64`, self-contained, offline)
- **Trạng thái ký số:** **Unsigned** (chưa ký chứng thư số Authenticode)

## Nội dung chính trong v1.0
- **Core Window Engine:** Liệt kê & lọc cửa sổ cấp cao, bù viền vô hình DWM từng cạnh (`<= 1 px` trên cửa sổ hỗ trợ), quy đổi DPI `PerMonitorV2`, tuần tự hóa thao tác và Hoàn tác theo giao dịch.
- **Layout Engine & 9 bố cục dựng sẵn:** `67:33`, `50:50`, `33:67`, `Ba cột`, `Một lớn, hai nhỏ`, `Bốn cửa sổ`, `Trên / Dưới`, `Toàn vùng có viền`, `Căn giữa`.
- **Custom Layout & Presets:** Tạo, nhân bản, chỉnh sửa, xóa preset tùy chỉnh (1–8 vùng), lưu ưu tiên theo từng màn hình.
- **Giao diện WPF & Chủ đề:** `Dark` (mặc định, accent `#849BFF`), `Light`, `Theo hệ thống`, điều hướng bàn phím và automation labels.
- **Quick Snap Interaction:** `Ctrl+Alt+Space` (Quick Layout), `Ctrl+Alt+Z`, `Ctrl+Alt+Left/Right`, `Shift + kéo` overlay trên từng màn hình; bảo toàn Windows Snap gốc.
- **Tích hợp hệ thống:** Khay hệ thống Win32, `Start with Windows` (`HKCU`), lưu cấu hình nguyên tử `.tmp` + `.bak`, hiệu ứng chuyển tiếp 120–180ms tôn trọng cài đặt giảm chuyển động Windows.

## Số liệu kiểm chứng & Hiệu năng thực tế (Windows 11 x64, 120 DPI, 12 logical cores)
- **Kiểm thử tự động (`Debug` & `Release`):** `70/70` test PASS, 0 cảnh báo, 0 lỗi.
- **Thời gian khởi động (5 lượt đo bản self-contained):** Median `729 ms`, Max `778 ms` (mục tiêu `< 2000 ms`).
- **Tài nguyên nhàn rỗi (15 giây, cửa sổ chính đang mở):** CPU `0.009%` (mục tiêu `< 0.5%`), Private Memory `99.82 MB`, Working Set `169.67 MB`.
- **Bảo mật gói phụ thuộc (`dotnet list package --vulnerable`):** `0` gói có lỗ hổng.

## Gói phát hành (`dist/`, sinh bởi `packaging/build-release.ps1`)
| Tệp | Kích thước | SHA-256 |
|---|---:|---|
| `SnapSpace-1.0.0-win-x64-portable.zip` | `63,321,426` bytes | `E40383DAE6C141623F093C402552A6B821C90D2A4ADA6A7C77B591F3C9D1850E` |
| `SnapSpace-1.0.0-win-x64-installer.zip` | `63,326,940` bytes | `1356BE5C3A247D325FB9AC0A7FD2A447A5E647D7043995938B7CF30D935E52D6` |

## Hạng mục phần cứng / thủ công còn chờ (`PENDING`)
- Kiểm thử phần cứng đa màn hình khác DPI (`W11`, `Q07`), khởi động lại phiên đăng nhập Windows (`I07`) và nghiệm thu sử dụng thực tế hằng ngày trên máy chủ dự án (`R08`).
