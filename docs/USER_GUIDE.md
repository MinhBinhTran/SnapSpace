# Hướng dẫn sử dụng SnapSpace v1.0 (Release Candidate)

## 1. Cài đặt & Khởi chạy
SnapSpace v1.0 được đóng gói dạng **self-contained (`win-x64`)**, chạy trực tiếp offline trên Windows 11 x64 mà không cần cài đặt thêm .NET Runtime và không yêu cầu quyền Administrator (`asInvoker`).

- **Bản Portable (`SnapSpace-1.0.0-win-x64-portable.zip`):** Giải nén vào thư mục bất kỳ và chạy `SnapSpace.App.exe`.
- **Bản Cài đặt (`SnapSpace-1.0.0-win-x64-installer.zip`):** Giải nén và chạy `Install-SnapSpace.cmd` (hoặc `install.ps1`). Ứng dụng mặc định cài vào `%LOCALAPPDATA%\Programs\SnapSpace`, tạo shortcut trong Start Menu, ghi danh sách tệp sở hữu vào `.snapspace-install-manifest.json` (schema v2) và đăng ký mục gỡ cài đặt trong **Windows Installed Apps**.

## 2. Giao diện SnapSpace Studio & Bảng màu
- **Không gian làm việc trực tiếp:** Hiển thị sơ đồ đa màn hình theo tỷ lệ và vị trí thực tế. Nhấp vào từng màn hình trên canvas để chọn và cấu hình riêng trong bảng **Inspector** bên phải.
- **Layout Dock & Bố cục của tôi:** Truy cập toàn bộ **9 bố cục dựng sẵn** (mặc định `67:33`) và bố cục tùy chỉnh (`1–8` vùng) qua `+ Tạo mới`, `Nhân bản`, `Sửa`, `Xóa`.
- **Màn hình & Hồ sơ:** Tự động nhận diện `Laptop Only`, `External Only`, `Extended`, `Duplicated`, `MultiMonitor` với tùy chọn độc lập theo từng màn hình. Chuyển hồ sơ không tự ý di chuyển cửa sổ đang mở.
- **Bảng màu & Giao diện:** Vào **Cài đặt → Giao diện & Bảng màu Studio** để chọn **Blue Steel** (mặc định) hoặc **Cyan Graphite**, cùng chế độ **Tối / Sáng / Theo hệ thống**.

## 3. Phím tắt & Kéo thả nhanh (Hoạt động cả khi đóng cửa sổ chính)
| Thao tác | Chức năng |
|---|---|
| `Ctrl+Alt+Space` | Mở cửa sổ **Quick Layout** (nhấn `1–9` hoặc `Enter` để áp dụng, `Esc` để đóng) |
| `Ctrl+Alt+Z` | Hoàn tác lần sắp xếp gần nhất |
| `Ctrl+Alt+Left / Right` | Đưa cửa sổ đang hoạt động vào vùng trái / phải của màn hình chứa cửa sổ |
| `Shift + kéo cửa sổ` | Hiện lưới vùng thả theo hồ sơ màn hình con trỏ; nhả `Shift` hoặc nhấn `Esc` để hủy |

- Kéo cửa sổ bình thường (không giữ `Shift`), `Win + Mũi tên` và `Win + Z` vẫn giữ nguyên **Windows Snap** gốc.

## 4. Chế độ chạy nền khay hệ thống (Tray-Only) & Gỡ cài đặt
- Khi bật **Đóng cửa sổ sẽ giải phóng giao diện và chạy nền chỉ với biểu tượng khay hệ thống**, nhấn `X` sẽ đóng hoàn toàn cửa sổ chính và giải phóng cây giao diện WPF, chỉ giữ lại biểu tượng khay hệ thống và engine nền (phím tắt, Shift-drag, Undo vẫn hoạt động).
- Nhấp đúp biểu tượng khay hệ thống để mở lại giao diện Studio; nhấp chuột phải để chọn **Mở SnapSpace**, **Quick Layout**, **Hoàn tác**, **Cài đặt** hoặc **Thoát** hoàn toàn.
- Cấu hình cá nhân được lưu offline tại `%LOCALAPPDATA%\SnapSpace\settings.json`.
- Để gỡ cài đặt: mở **Settings → Apps → Installed apps → SnapSpace → Uninstall** hoặc chạy `Uninstall-SnapSpace.cmd` trong thư mục cài đặt. Bộ gỡ cài đặt chỉ xóa các tệp thuộc sở hữu của SnapSpace trong manifest, giữ nguyên tệp khác và mặc định giữ lại `settings.json` (dùng `uninstall.ps1 -RemoveUserSettings` nếu muốn xóa sạch cả cấu hình).

## 5. Giới hạn đã biết
- Không tự động sắp xếp cửa sổ của tiến trình chạy với quyền Administrator cao hơn (UIPI) khi SnapSpace chạy ở mức quyền thường (`asInvoker`).
- Cửa sổ đang thu nhỏ (`Minimized`) hoặc toàn màn hình (`Fullscreen`) được bỏ qua an toàn; cửa sổ có kích thước tối thiểu lớn hơn vùng đích sẽ trả về kết quả giới hạn (`PartialOrDegraded`) kèm thông báo rõ ràng.
- Bản phát hành v1.0.0 Release Candidate hiện chưa ký số Authenticode (**Unsigned**) và chưa kèm tệp `LICENSE` công khai.
