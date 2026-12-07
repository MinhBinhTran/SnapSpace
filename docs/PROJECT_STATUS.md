# Trạng thái dự án SnapSpace

Tài liệu này tổng hợp trạng thái hiện tại của dự án từ các bàn giao đã xác minh, loại bỏ hoàn toàn thông tin cá nhân và chẩn đoán riêng theo máy để phục vụ cộng tác qua GitHub.

## 1. Kết quả nghiệm thu Session 01–07
- **S01–S06:** PASS (`65/65` test PASS).
- **S07 (Custom Layout & Presets — Gate A/B/C):** PASS ([docs/sessions/S07_DESIGN.md](sessions/S07_DESIGN.md)).
  - Triển khai `LayoutPresetManager`, `CustomLayoutEditorWindow`, quản lý tạo/nhân bản/sửa/xóa preset, lưu `CustomLayouts` + `PreferredLayoutByMonitor` vào `settings.json`, giữ nguyên 9 bố cục dựng sẵn và fallback an toàn khi thiếu màn hình/preset.
  - `Debug` & `Release`: 0 warnings, 0 errors, `70/70` test đạt (`P01–P05` PASS). Smoke test Release đạt (`ExitCode=0`).

## 2. Vấn đề đã biết / hoãn xử lý
- **Kiểm thử phần cứng đa màn hình mixed-DPI (`W11`, `Q07`):** Đang `PENDING` trên phần cứng thực do môi trường kiểm thử hiện tại chỉ có 1 màn hình.
- **Kiểm thử khởi động lại phiên đăng nhập Windows (`I07`):** Ghi `PENDING` cho xác nhận thủ công trên máy thực.
- **NuGet audit offline (`NU1900`):** Giữ nguyên cấu hình NuGet chuẩn.

## 3. Các phiên đang chờ (Pending Sessions)
- **S08 · Final Acceptance & Release** *(Tiếp theo — bắt đầu từ Gate A)*

## 4. Yêu cầu nghiệm thu và ủy quyền hiện tại
- Chủ dự án đã phê duyệt **ủy quyền phát triển tự chủ từ S02 đến S08** (`Gate A → Gate B → Gate C`, commit, push nhánh tính năng, mở và merge Pull Request vào `main` sau khi kiểm chứng đạt, chỉ dừng xin ý kiến khi gặp điểm nghẽn, thay đổi kiến trúc/yêu cầu lớn hoặc hạng mục thủ công không thể tự thực hiện).
- Bước phát triển kế tiếp là **Session 08 — Final Acceptance & Release**.
