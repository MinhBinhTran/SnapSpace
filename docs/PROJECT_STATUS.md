# Trạng thái dự án SnapSpace

Tài liệu này tổng hợp trạng thái hiện tại của dự án từ các bàn giao đã xác minh, loại bỏ hoàn toàn thông tin cá nhân và chẩn đoán riêng theo máy để phục vụ cộng tác qua GitHub.

## 1. Kết quả nghiệm thu Session 01–03
- **S01 (Project Foundation & S01.1 Bugfix):** PASS & đã được chủ dự án nghiệm thu.
- **S02 (Core Window Engine — Gate A/B/C):** PASS. Hoàn tất `Core` geometry/models, Win32/DWM/DPI interop, discovery & eligibility, per-edge compensation, placement transaction và Undo stack (`33/33` test PASS).
- **S03 (Layout Engine — Gate A/B/C):** PASS ([docs/sessions/S03_DESIGN.md](sessions/S03_DESIGN.md)).
  - Triển khai `LayoutEngine`, `BuiltInLayouts` (9 bố cục dựng sẵn), `LayoutGapLimits` (`Outer 0..64`, `Inner 0..48`), làm tròn tích lũy deterministic, hợp đồng `NormalizedBounds` dùng chung với preview, và `LayoutApplicationService`.
  - `Debug` & `Release`: 0 warnings, 0 errors, `52/52` test đạt (`L01–L08` PASS).

## 2. Trạng thái triển khai hiện tại
- **`SnapSpace.Core` (`net10.0`):** Độc lập hoàn toàn với WPF và Win32; chứa hình học, mô hình cửa sổ và Layout Engine.
- **`SnapSpace.Windows` (`net10.0-windows`):** `SingleInstance`, `Win32WindowPlatform`, `WindowDiscoveryService`, `UndoHistory`, `WindowPlacementService`, `LayoutApplicationService`.
- **`SnapSpace.App` (`net10.0-windows`, WPF):** Shell nền tảng S01 (sẽ nâng cấp đầy đủ ở S04).
- **Tests:** `SnapSpace.Core.Tests` (`29` test cases) và `SnapSpace.Windows.Tests` (`23` test cases).

## 3. Vấn đề đã biết / hoãn xử lý
- **Điều hướng nội dung bằng bàn phím (`Tab`):** Được đánh dấu N/A ở S01 vì shell tĩnh; sẽ triển khai đầy đủ ở **S04 — User Interface**.
- **Kiểm thử phần cứng đa màn hình mixed-DPI (`W11`):** Đang `PENDING` trên phần cứng thực do môi trường kiểm thử hiện tại chỉ có 1 màn hình; logic đã kiểm chứng qua `FakeWindowPlatform`.
- **NuGet audit offline (`NU1900`):** Giữ nguyên cấu hình NuGet chuẩn.

## 4. Các phiên đang chờ (Pending Sessions)
Theo [ROADMAP.md](ROADMAP.md):
- **S04 · User Interface** *(Tiếp theo — bắt đầu từ Gate A)*
- **S05 · Quick Snap Interaction**
- **S06 · System Integration**
- **S07 · Custom Layout & Presets**
- **S08 · Final Acceptance & Release**

## 5. Yêu cầu nghiệm thu và ủy quyền hiện tại
- Chủ dự án đã phê duyệt **ủy quyền phát triển tự chủ từ S02 đến S08** (`Gate A → Gate B → Gate C`, commit, push nhánh tính năng, mở và merge Pull Request vào `main` sau khi kiểm chứng đạt, chỉ dừng xin ý kiến khi gặp điểm nghẽn, thay đổi kiến trúc/yêu cầu lớn hoặc hạng mục thủ công không thể tự thực hiện).
- Bước phát triển kế tiếp là **Session 04 — User Interface**.
