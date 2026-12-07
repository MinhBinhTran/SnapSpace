# Baseline sản phẩm

SnapSpace bố trí cửa sổ hiện có với khoảng cách nhìn thấy giữa các cửa sổ và cạnh vùng làm việc màn hình. Ưu tiên đơn giản, chất lượng, phản hồi nhanh và runtime nhẹ.

| Hạng mục | Baseline |
| --- | --- |
| Nền tảng | Windows 11 x64, C#, .NET 10 LTS, WPF theo phong cách Fluent, MVVM nhẹ |
| Tích hợp | Win32 và DWM cho quản lý cửa sổ, System.Text.Json cho settings, xUnit cho test, Git cho phiên bản |
| Giao diện | Dark Mode mặc định, góc bo Windows 11, accent #849BFF, tiếng Việt |
| Bố cục | 67:33 mặc định, outer gap 14 DIP, inner gap 12 DIP. Tùy chỉnh khi tính năng settings được triển khai |
| Tùy chọn bật theo baseline | System Tray, Start with Windows, Undo Layout và animation chuyển tiếp |
| Vận hành | Offline, quyền người dùng thường, giữ Windows Snap. Không có dịch vụ đám mây, tài khoản, telemetry hoặc tiến trình dịch vụ riêng |

S01 Gate B hiện có shell, preview tĩnh, manifest DPI và mutex Single Instance. Các tùy chọn sản phẩm còn lại được đưa vào các gate sau.

Mục tiêu benchmark gồm CPU nhàn rỗi dưới 0,5%, bộ nhớ dưới 100 MB, Quick Layout dưới 150 ms, startup dưới 2 giây, animation khoảng 120–180 ms và sai số gap nhìn thấy tối đa một pixel vật lý trên cửa sổ được hỗ trợ. Các mức DPI mục tiêu là 100%, 125%, 150%, 175% và 200%. Đây là mục tiêu cần đo thực tế.
