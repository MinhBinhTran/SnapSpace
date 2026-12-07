# Hướng dẫn làm việc với SnapSpace

## Nguyên tắc cốt lõi
- Đặt sự đơn giản, chất lượng, tốc độ thao tác và chi phí runtime thấp lên trước. Dùng tiếng Anh cho mã và định danh kỹ thuật, tiếng Việt cho UI và phần giải thích.
- Xác định thư mục gốc của repository (nơi chứa `SnapSpace.slnx`) làm workspace thực tế trên máy hiện tại; luôn dùng đường dẫn tương đối theo repository và không giả định đường dẫn ổ đĩa hay thư mục cố định theo máy.
- Đọc `START_HERE.md`, `HANDOFF.md`, `docs/PROJECT_STATUS.md` và các tài liệu trong `docs/` trước khi bắt đầu.
- Giữ `SnapSpace.Core` độc lập hoàn toàn với WPF và Win32. Giữ Windows Snap gốc và quyền chạy thông thường (`asInvoker`). Test tự động mặc định phải an toàn cho desktop và cài đặt người dùng.

## Quy trình cộng tác & phát triển (Ủy quyền tự chủ S02–S08)
- **Phạm vi ủy quyền:** Chủ dự án đã phê duyệt phát triển tự chủ từ **S02 đến S08**. Nhà phát triển và AI agent được phép tự hoàn thành tuần tự `Gate A` → `Gate B` → `Gate C`, tạo commit, push nhánh tính năng, mở Pull Request và merge vào `main` mà không cần chờ phê duyệt bắt buộc của chủ dự án ở từng gate/session.
- **Điều kiện merge & nghiệm thu:**
  - Chỉ được merge Pull Request vào `main` sau khi mọi kiểm chứng liên quan đã đạt (`PASS`).
  - Tuyệt đối không bịa đặt kết quả test hoặc kết quả nghiệm thu thủ công.
- **Điều kiện dừng bắt buộc (Escalation):** Dừng lại và xin ý kiến chủ dự án ngay khi gặp:
  - Điểm nghẽn chưa thể tự giải quyết (unresolved blockers).
  - Thay đổi kiến trúc lớn (major architectural changes).
  - Thay đổi yêu cầu sản phẩm (product requirement changes).
  - Hạng mục nghiệm thu thủ công không thể tự thực hiện.
- **Nhánh, Pull Request & bảo vệ repository:**
  - Không commit mã triển khai trực tiếp lên nhánh `main`; mọi triển khai phải thực hiện trên nhánh tính năng riêng (ví dụ: `feature/s02-window-engine` cho S02) rồi mở Pull Request vào `main`.
  - Không thay đổi quyền truy cập repository, branch protection, hoặc `CODEOWNERS`.
  - Tuyệt đối không `force push` hoặc xóa nhánh `main`.
- **Bàn giao an toàn cho repository:**
  - Báo cáo chi tiết cục bộ đặt tại `report/` (được Git bỏ qua).
  - Sau mỗi session hoàn tất, cập nhật tài liệu bàn giao trong repository (`HANDOFF.md`, `docs/PROJECT_STATUS.md`) đã loại bỏ hoàn toàn thông tin cá nhân, đường dẫn riêng của máy và dữ liệu chẩn đoán cục bộ.
- **Kiểm chứng cuối gate:** Chạy và ghi rõ trạng thái restore, Debug/Release build, test tự động và các smoke test liên quan theo bằng chứng thực tế (`PASS`, `FAIL` hoặc `PENDING`).
