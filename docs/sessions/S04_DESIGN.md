# Session 04 — Thiết kế kỹ thuật User Interface (Gate A)

## 1. Mục tiêu và kiến trúc UI
Xây dựng giao diện quản lý chính cho **SnapSpace** bằng WPF (`.NET 10`, MVVM nhẹ, không phụ thuộc thư viện bên thứ ba nặng), kết nối trực tiếp với `WindowDiscoveryService`, `WindowPlacementService` và `LayoutApplicationService`.

## 2. Cấu trúc hai màn hình chính
- **Thanh điều hướng đầu cửa sổ:** Hai tab `Bố cục` và `Cài đặt`, đi kèm trạng thái nhanh (số cửa sổ khả dụng, nút `Làm mới`).
- **View 1 — Bố cục (`Layouts`):**
  1. **Thanh chọn màn hình & thông số:** ComboBox chọn màn hình hiển thị (`MonitorInfo`), hiển thị độ phân giải và tỷ lệ DPI (`125%`, v.v.); thanh trượt + ô giá trị `Outer Gap (0–64 DIP)` và `Inner Gap (0–48 DIP)` kèm quy đổi pixel vật lý trực tiếp; nút `Đặt lại 14/12`.
  2. **Thư viện 9 bố cục (`Layout Gallery`):** Danh sách 9 thẻ có preview trực tiếp (`LayoutPreviewControl`) theo tỷ lệ `WorkArea` của màn hình đang chọn.
  3. **Bản xem trước lớn (`Live Preview`) & Gán cửa sổ vào vùng (`Zone Assignment`):**
     - `LayoutPreviewControl` vẽ trực tiếp từ `ComputedLayout.Zones[i].NormalizedBounds` (cùng hợp đồng với placement).
     - Danh sách vùng (`Vùng 1`, `Vùng 2`, ...) với ComboBox chọn cửa sổ hoặc `(Để trống)`; tự động bỏ chọn nếu người dùng gán cùng một cửa sổ vào vùng khác để đảm bảo 1 cửa sổ tối đa 1 vùng.
     - Nút `Tự động gán` (gán theo Z-order), `Áp dụng` (`ApplyCommand`) và `Hoàn tác` (`UndoCommand`).
  4. **Thanh phản hồi trạng thái (`Status Banner`):** Hiển thị rõ thông báo tiếng Việt khi thành công, áp dụng một phần (`PartialOrDegraded`), cửa sổ đã đóng giữa chừng, từ chối quyền (`AccessDenied`), hoặc không có cửa sổ hợp lệ.
- **View 2 — Cài đặt (`Settings`):**
  - **Giao diện:** Chọn theme `Tối` (mặc định), `Sáng`, `Theo hệ thống`, giữ accent `#849BFF`.
  - **Hành vi đặt cửa sổ:** Tùy chọn `Khôi phục cửa sổ đang phóng to trước khi đặt` (`AllowRestoreMaximized`).
  - **Các mục chưa kích hoạt (S05–S07):** Hiển thị trạng thái `disabled` minh bạch cho Phím tắt & Shift-kéo (S05), Khay hệ thống / Khởi động cùng Windows / Lưu cấu hình / Hiệu ứng (S06) và Bố cục tùy chỉnh (S07).

## 3. Chủ đề, khả năng truy cập & responsiveness
- **Theme:** `DarkTheme.xaml` (mặc định), `LightTheme.xaml`, `ThemeManager` đồng bộ thanh tiêu đề DWM (`DWMWA_USE_IMMERSIVE_DARK_MODE`). Góc bo Windows 11 (`DWMWCP_ROUND = 2`) khi `Normal`, bỏ ép góc bo (`0`) khi `Maximized`.
- **Responsive:** `Width="980"`, `Height="680"`, `MinWidth="420"`, `MinHeight="340"`, `ResizeMode="CanResize"`, `ScrollViewer` chống cắt/chồng lấn chữ.
- **Bàn phím & UIA:** Hỗ trợ `Tab` / `Shift+Tab`, `Enter` / `Space`, `Esc` (xóa thông báo tạm hoặc trả focus), `AutomationProperties.Name` và `AutomationProperties.HeadingLevel` đầy đủ.
- **An toàn thao tác:** Thay đổi màn hình, bố cục hoặc slider chỉ cập nhật preview, **tuyệt đối không** di chuyển cửa sổ bên ngoài cho tới khi nhấn `Áp dụng`.
