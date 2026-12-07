# Session 02 — Gate A: Thiết kế kỹ thuật Core Window Engine

## 1. Mục tiêu và ngữ cảnh
Xây dựng thiết kế kỹ thuật hoàn chỉnh cho **Core Window Engine** trong `SnapSpace.Windows` (và các model/abstraction thuần cần thiết trong `SnapSpace.Core` nếu phù hợp, giữ `Core` độc lập hoàn toàn với WPF và Win32).

- **Nhánh triển khai dự kiến (tạo khi bắt đầu Gate B):** `feature/s02-window-engine`
- **Phạm vi Gate A:** Chỉ khảo sát, phân tích và lập tài liệu thiết kế kỹ thuật. **Không** sửa mã nguồn sản phẩm trong Gate A.
- **Ủy quyền tự chủ:** Theo phê duyệt `S02`–`S08`, sau khi hoàn tất Gate A và không có điểm nghẽn hay thay đổi lớn cần xác nhận, agent được phép chuyển tiếp sang tạo nhánh `feature/s02-window-engine` cho Gate B.

## 2. Phạm vi kỹ thuật bắt buộc của S02
Thiết kế phải bao quát đầy đủ các thành phần sau:

1. **Window Discovery (`EnumWindows`):**
   - Liệt kê cửa sổ cấp cao (top-level windows) theo Z-order.
   - Đọc thông tin nhận dạng tối thiểu (HWND, PID, process identity khi cần xác thực, title, class name, style/ex-style).
2. **Window Eligibility Filtering:**
   - Loại bỏ cửa sổ ẩn (`IsWindowVisible`), cửa sổ bị DWM cloak (`DWMWA_CLOAKED`), tool windows (`WS_EX_TOOLWINDOW`), cửa sổ con/owned không phù hợp, cửa sổ của chính SnapSpace, cửa sổ minimized (`IsIconic`) hoặc fullscreen tùy chính sách S02.
   - Xác định khả năng thay đổi kích thước (`WS_THICKFRAME` / `WS_MAXIMIZEBOX`) và ràng buộc `WM_GETMINMAXINFO` / kích thước tối thiểu-tối đa.
   - Xử lý cửa sổ elevated (UIPI): chạy ở quyền `asInvoker`, phát hiện và báo cáo cửa sổ bị từ chối thay vì crash hoặc leo thang đặc quyền.
3. **Win32 / DWM Geometry & Frame Compensation:**
   - Phân biệt `GetWindowRect` (bao gồm viền resize vô hình) và `DwmGetWindowAttribute(..., DWMWA_EXTENDED_FRAME_BOUNDS)` (khung hiển thị thực tế).
   - Tính độ lệch từng cạnh (`left`, `top`, `right`, `bottom`) trong cùng hệ tọa độ vật lý để bù viền khi đặt cửa sổ.
   - Giới hạn sai số gap nhìn thấy tối đa 1 pixel vật lý trên cửa sổ được hỗ trợ.
4. **Monitor Work Areas & Topology:**
   - Dùng `MonitorFromWindow` / `EnumDisplayMonitors` và `GetMonitorInfoW` để lấy `rcMonitor` và `rcWork` (tôn trọng taskbar).
   - Hỗ trợ đa màn hình, tọa độ desktop ảo có dấu (bao gồm tọa độ âm).
5. **DPI Handling (`PerMonitorV2`):**
   - Đọc DPI theo màn hình đích / cửa sổ (`GetDpiForMonitor` / `GetDpiForWindow`).
   - Quy đổi gap từ DIP (96 DPI) sang pixel vật lý tại màn hình đích; tránh suy diễn từ DPI của cửa sổ bên thứ ba có DPI awareness khác.
   - Xử lý trường hợp viền DWM thay đổi khi cửa sổ di chuyển sang màn hình có DPI khác (tối đa một lần hiệu chỉnh có điều kiện sau khi đặt).
6. **Window Placement:**
   - Dùng `SetWindowPos` (giữ activation/Z-order phù hợp) hoặc `DeferWindowPos` khi cần, sau đó đọc lại bounds thực tế để xác minh kết quả.
   - Kiểm tra lại tính hợp lệ của HWND (`IsWindow`) và danh tính tiến trình ngay trước thao tác.
   - Chính sách xử lý cửa sổ đang maximized (restore trước khi đặt hoặc theo quy tắc rõ ràng) và cửa sổ không vừa vùng đích.
7. **State Snapshots & Undo:**
   - Dùng `GetWindowPlacement` để chụp trạng thái trước batch và `SetWindowPlacement` để khôi phục nguyên trạng (`WINDOWPLACEMENT`).
   - Hỗ trợ ghi nhận các cửa sổ đã thay đổi khi batch chỉ áp dụng được một phần (partial apply) để Undo an toàn phần đã thực hiện.
8. **Reliability & Edge Cases:**
   - Xử lý HWND đóng giữa chừng, HWND bị tái sử dụng, cửa sổ treo/không phản hồi (tránh block UI thread), thay đổi topology màn hình trong lúc thao tác.
   - Bảo toàn **Windows Snap** gốc của hệ điều hành.
9. **Verification Design:**
   - **Unit test an toàn cho desktop:** Kiểm thử thuần logic hình học/bù viền/lọc bằng interface/fake trong `SnapSpace.Core.Tests` và `SnapSpace.Windows.Tests` mà không di chuyển cửa sổ thật của người dùng.
   - **Integration / Smoke test có kiểm soát:** Kịch bản kiểm thử trên cửa sổ thử nghiệm riêng của test harness (hoặc manual checklist) ở các mức DPI `100%`, `125%`, `150%`, `175%`, `200%` và mixed-DPI.

## 3. Tiêu chí hoàn tất Gate A (Deliverables)
1. Tài liệu thiết kế kỹ thuật chi tiết cho S02 (định nghĩa các kiểu dữ liệu, interface giữa `Core` và `Windows`, luồng Win32/DWM, chiến lược xử lý lỗi và kế hoạch test).
2. Danh sách tệp dự kiến tạo mới / chỉnh sửa cho Gate B.
3. Rà soát rủi ro và câu hỏi cần chủ dự án xác nhận (nếu có).
4. **Chuyển tiếp sang Gate B:** Nếu không phát sinh điểm nghẽn, thay đổi kiến trúc lớn hoặc thay đổi yêu cầu sản phẩm cần xin ý kiến chủ dự án, tạo nhánh `feature/s02-window-engine` từ `main` để triển khai Gate B.
