# Kiến trúc

| Project | Trách nhiệm | Tham chiếu |
| --- | --- | --- |
| SnapSpace.Core | Baseline layout và phần hình học thuần trong tương lai, net10.0 | Không có |
| SnapSpace.Windows | Single Instance, adapter Win32 và DWM cho window engine trong tương lai, net10.0-windows | Core |
| SnapSpace.App | Shell WPF, theme, ViewModel nhẹ và composition root, net10.0-windows | Core, Windows |
| SnapSpace.Core.Tests | Kiểm thử mặc định sản phẩm, net10.0 | Core |
| SnapSpace.Windows.Tests | Kiểm thử mutex dùng tên riêng, net10.0-windows | Windows |

## Biên DPI

Manifest đặt PerMonitorV2 trước khi tạo HWND, asInvoker và khai báo tương thích Windows hiện đại. WPF trình bày theo DIP. Gap lưu theo DIP tại 96 DPI. Window engine tương lai đổi gap sang pixel vật lý tại biên màn hình đích rồi tính vùng đặt theo tọa độ desktop vật lý có dấu. Giữ tọa độ âm, dùng work area của màn hình và bù viền DWM trong cùng hệ tọa độ. Kiểm tra giới hạn kích thước, HWND mất hiệu lực và thay đổi DPI trước khi hoàn tất placement.

## Vòng đời

App giữ mutex Local theo SID người dùng và phiên trên UI thread. Lần mở thứ hai thoát trước khi tạo cửa sổ. Khi chủ sở hữu thoát bất thường, Windows cho phép tiến trình sau lấy mutex bị abandoned. App dùng Windows chrome chuẩn và yêu cầu DWM áp dụng title bar tối, góc bo khi hỗ trợ. Lời gọi DWM hiện chỉ phục vụ diện mạo shell.

Test tự động chỉ đọc mặc định sản phẩm và kiểm tra mutex tên ngẫu nhiên. Kiểm tra hiển thị WPF, chrome, scaling và hành vi nhiều tiến trình nằm ở smoke test.
