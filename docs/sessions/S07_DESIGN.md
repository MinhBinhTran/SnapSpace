# Session 07 — Thiết kế kỹ thuật Custom Layout & Presets (Gate A)

## 1. Mục tiêu
Cho phép người dùng tạo, nhân bản, chỉnh sửa, đổi tên và xóa các bố cục tùy chỉnh (tối đa 8 vùng) với live preview trực tiếp, lưu trữ bền vững trong `settings.json`, tích hợp đầy đủ với Quick Layout, chọn màn hình, `Apply` và `Undo`.

## 2. Thiết kế mô hình & kiểm tra hợp lệ (`LayoutPresetManager`)
- **Mẫu bố cục hỗ trợ (`CustomPresetTemplateKind`):**
  - `TwoColumns` (ví dụ `60:40`, `75:25`, tỷ lệ chính `15..85%`)
  - `TwoRows` (chia 2 hàng theo tỷ lệ `15..85%`)
  - `ThreeColumns` (3 cột với trọng số tùy chỉnh, từng cột `>= 10%`)
  - `MainAndTwoSide` (1 vùng chính trái + 2 vùng phụ phải)
  - `MainAndThreeSide` (1 vùng chính trái + 3 vùng phụ phải)
  - `Grid2x2`, `Grid3x2`, `Grid2x3` (lưới đến 6 vùng)
  - `Centered` (vùng căn giữa với rộng/cao `20..100%`)
- **Bảo toàn built-in:** 9 bố cục dựng sẵn (`IsBuiltIn = true`) không bị ghi đè trực tiếp; muốn tùy biến phải dùng thao tác `Nhân bản` để tạo bản sao `IsBuiltIn = false`.
- **An toàn dữ liệu & fallback:**
  - Chuyển đổi hai chiều `LayoutDefinition <-> CustomLayoutDto` qua `LayoutEngine.ValidateDefinition`.
  - Khi nạp từ `settings.json`, bỏ qua các preset hỏng hoặc trùng ID mà không làm mất các preset hợp lệ khác.
  - Lưu `PreferredLayoutByMonitor` theo từng màn hình; nếu màn hình mất hoặc preset đã bị xóa, tự động fallback về `split-67` mà không tự động `Apply` lên cửa sổ khi khởi động.

## 3. Giao diện trình chỉnh sửa (`CustomLayoutEditorWindow`)
- Hộp thoại modal gọn nhẹ theo theme Dark/Light hiện hành: nhập tên bố cục, chọn mẫu, kéo thanh trượt tỷ lệ hoặc bấm nút tỷ lệ nhanh (`60:40`, `75:25`, `70:30`), xem `LayoutPreviewControl` thời gian thực theo màn hình + gap hiện tại.
- Nút `+ Tạo mới`, `Nhân bản`, `Sửa`, `Xóa` (có xác nhận khi xóa) đặt cạnh thư viện bố cục.
