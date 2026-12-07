# Hướng dẫn sử dụng SnapSpace v1.0

## 1. Cài đặt & Khởi chạy
SnapSpace v1.0 được đóng gói dạng **self-contained (`win-x64`)**, chạy trực tiếp offline trên Windows 11 x64 mà không cần cài đặt thêm .NET Runtime và không yêu cầu quyền Administrator (`asInvoker`).

- **Bản Portable (`SnapSpace-1.0.0-win-x64-portable.zip`):** Giải nén vào thư mục bất kỳ và chạy `SnapSpace.App.exe`.
- **Bản Cài đặt (`SnapSpace-1.0.0-win-x64-installer.zip`):** Giải nén và chạy `Install-SnapSpace.cmd` (hoặc `install.ps1`). Ứng dụng được cài vào `%LOCALAPPDATA%\Programs\SnapSpace`, tạo shortcut trong Start Menu và đăng ký mục gỡ cài đặt trong **Windows Installed Apps**.

## 2. Sắp xếp cửa sổ từ giao diện chính
1. Chọn **Màn hình đích** (hỗ trợ đa màn hình, tự động quy đổi DPI `100%–200%`).
2. Điều chỉnh **Lề ngoài** (`0–64 DIP`, mặc định `14`) và **Khoảng cách trong** (`0–48 DIP`, mặc định `12`).
3. Chọn một trong **9 bố cục dựng sẵn** hoặc tạo bố cục riêng qua nút **+ Tạo mới** / **Nhân bản**.
4. Chọn cửa sổ cho từng vùng (hoặc nhấn **Tự động gán**). Thay đổi trên giao diện chỉ cập nhật bản xem trước; cửa sổ thật chỉ di chuyển khi bạn nhấn **Áp dụng**.
5. Nhấn **Hoàn tác** để khôi phục vị trí và trạng thái trước lần áp dụng gần nhất.

## 3. Phím tắt & Kéo thả nhanh
| Thao tác | Chức năng |
|---|---|
| `Ctrl+Alt+Space` | Mở cửa sổ **Quick Layout** (nhấn `1–9` hoặc `Enter` để áp dụng, `Esc` để đóng) |
| `Ctrl+Alt+Z` | Hoàn tác lần sắp xếp gần nhất |
| `Ctrl+Alt+Left / Right` | Đưa cửa sổ đang hoạt động vào vùng trái / phải |
| `Shift + kéo cửa sổ` | Hiện lưới vùng thả trên màn hình con trỏ; nhả `Shift` hoặc nhấn `Esc` để hủy |

- Kéo cửa sổ bình thường (không giữ `Shift`), `Win + Mũi tên` và `Win + Z` vẫn giữ nguyên **Windows Snap** gốc.

## 4. Khay hệ thống, Khởi động cùng Windows & Gỡ cài đặt
- Khi bật **Thu nhỏ vào khay hệ thống khi nhấn nút đóng**, nhấn `X` sẽ ẩn cửa sổ vào khay hệ thống. Nhấp chuột phải vào biểu tượng khay để mở **Mở SnapSpace**, **Quick Layout**, **Hoàn tác**, **Cài đặt** hoặc **Thoát** hoàn toàn.
- Cấu hình cá nhân được lưu offline tại `%LOCALAPPDATA%\SnapSpace\settings.json`.
- Để gỡ cài đặt: mở **Settings -> Apps -> Installed apps -> SnapSpace -> Uninstall** hoặc chạy `Uninstall-SnapSpace.cmd` trong thư mục cài đặt. Mặc định giữ lại `settings.json` khi nâng cấp hoặc gỡ cài đặt (dùng `uninstall.ps1 -RemoveUserSettings` nếu muốn xóa sạch cả cấu hình).

## 5. Giới hạn đã biết
- Không tự động sắp xếp cửa sổ của tiến trình chạy với quyền Administrator cao hơn (UIPI) khi SnapSpace chạy ở mức quyền thường (`asInvoker`).
- Cửa sổ đang thu nhỏ (`Minimized`) hoặc toàn màn hình (`Fullscreen`) được bỏ qua an toàn; cửa sổ có kích thước tối thiểu lớn hơn vùng đích sẽ trả về kết quả giới hạn (`PartialOrDegraded`) kèm thông báo rõ ràng.
- Bản phát hành v1.0 hiện chưa ký số Authenticode (**Unsigned**).
