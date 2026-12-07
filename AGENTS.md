# Hướng dẫn làm việc với SnapSpace

- Đặt sự đơn giản, chất lượng, tốc độ thao tác và chi phí runtime thấp lên trước. Dùng tiếng Anh cho mã và định danh kỹ thuật, tiếng Việt cho UI và phần giải thích.
- Đọc HANDOFF.md và các tài liệu trong docs/ trước khi bắt đầu. Phạm vi thực hiện dựa trên gate được người dùng phê duyệt.
- Giữ Core độc lập với WPF và Win32. Giữ Windows Snap và quyền chạy thông thường. Test mặc định phải an toàn cho desktop và cài đặt người dùng.
- Dùng thư mục gốc solution làm workspace. Báo cáo chi tiết của phiên đặt tại report/, được Git bỏ qua. HANDOFF.md ở root chứa bàn giao đã loại thông tin riêng của máy.
- Cuối gate, chạy hoặc ghi trạng thái restore, Debug/Release build và test, cùng các smoke test liên quan. Ghi rõ PASS, FAIL hoặc PENDING theo bằng chứng. Dừng ở ranh giới gate và chờ người dùng nghiệm thu trước khi sang session tiếp theo.
