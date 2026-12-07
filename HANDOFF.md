# Bàn giao S01.1

Shell dùng chrome Windows chuẩn và preview tĩnh 67:33 co giãn đồng tỷ lệ. Bản trước và bản sửa đều qua ba vòng maximize/restore bằng lệnh hệ thống trên màn hình kiểm tra. Bản sửa đã được kiểm tra bố cục WPF ở năm kích thước. Chưa tái hiện được lỗi maximize/restore qua đúng thao tác người dùng đã dùng.

## Nghiệm thu Gate C

1. Chạy `dotnet run --project src/SnapSpace.App -c Release --no-build`. Thử nút Maximize/Restore, nhấp đúp thanh tiêu đề, Win+Up/Win+Down và Alt+Space rồi chọn lệnh tương ứng. Xác nhận vùng tối đa hóa đúng và khôi phục về bounds trước đó.
2. Kéo cạnh từ cửa sổ rộng về gần kích thước tối thiểu. Kiểm tra không chồng nội dung, preview không méo, có thể cuộn dọc khi cần và Windows Snap hoạt động. Điều hướng nội dung bằng Tab là N/A vì shell chỉ có nội dung tĩnh.
3. Chạy lệnh ở terminal thứ hai. Xác nhận lần mở thứ hai thoát sạch và cửa sổ thứ nhất vẫn chạy. Sau khi đóng cửa sổ thứ nhất, mở lại để xác nhận khởi động bình thường.

Xem báo cáo chi tiết trong `report/` và [roadmap tám phiên](docs/ROADMAP.md). Chờ người dùng nghiệm thu S01.1 và phê duyệt trước khi bắt đầu S02 Core Window Engine.
