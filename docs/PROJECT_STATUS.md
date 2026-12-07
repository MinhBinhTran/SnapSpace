# Trạng thái dự án SnapSpace

Tài liệu này tổng hợp trạng thái hiện tại của dự án từ các bàn giao đã xác minh, loại bỏ hoàn toàn thông tin cá nhân và chẩn đoán riêng theo máy để phục vụ cộng tác qua GitHub.

## 1. Kết quả nghiệm thu Session 01–04
- **S01 (Project Foundation & S01.1 Bugfix):** PASS & đã được chủ dự án nghiệm thu.
- **S02 (Core Window Engine — Gate A/B/C):** PASS (`33/33` test PASS).
- **S03 (Layout Engine — Gate A/B/C):** PASS ([docs/sessions/S03_DESIGN.md](sessions/S03_DESIGN.md), `52/52` test PASS).
- **S04 (User Interface — Gate A/B/C):** PASS ([docs/sessions/S04_DESIGN.md](sessions/S04_DESIGN.md)).
  - Triển khai giao diện WPF MVVM nhẹ (`MainViewModel`, `LayoutPreviewControl`, `Dark/Light/System` theme, `Bố cục` & `Cài đặt`, `AutomationProperties`, `Apply`/`Undo` nối service thật, các mục S05–S07 disabled minh bạch).
  - `Debug` & `Release`: 0 warnings, 0 errors, `55/55` test đạt (`U01–U07` PASS). Smoke test `SnapSpace.App` Release đạt (`ExitCode=0`).

## 2. Trạng thái triển khai hiện tại
- **`SnapSpace.Core` (`net10.0`):** Độc lập hoàn toàn với WPF và Win32; chứa hình học, mô hình cửa sổ và Layout Engine.
- **`SnapSpace.Windows` (`net10.0-windows`):** `SingleInstance`, `Win32WindowPlatform`, `WindowDiscoveryService`, `UndoHistory`, `WindowPlacementService`, `LayoutApplicationService`.
- **`SnapSpace.App` (`net10.0-windows`, WPF):** Giao diện quản lý chính hoàn chỉnh cho 9 bố cục dựng sẵn, theme, gap và gán cửa sổ.
- **Tests:** `SnapSpace.Core.Tests` (`29` test cases) và `SnapSpace.Windows.Tests` (`26` test cases).

## 3. Vấn đề đã biết / hoãn xử lý
- **Kiểm thử phần cứng đa màn hình mixed-DPI (`W11`):** Đang `PENDING` trên phần cứng thực do môi trường kiểm thử hiện tại chỉ có 1 màn hình; logic đã kiểm chứng qua `FakeWindowPlatform`.
- **NuGet audit offline (`NU1900`):** Giữ nguyên cấu hình NuGet chuẩn.

## 4. Các phiên đang chờ (Pending Sessions)
Theo [ROADMAP.md](ROADMAP.md):
- **S05 · Quick Snap Interaction** *(Tiếp theo — bắt đầu từ Gate A)*
- **S06 · System Integration**
- **S07 · Custom Layout & Presets**
- **S08 · Final Acceptance & Release**

## 5. Yêu cầu nghiệm thu và ủy quyền hiện tại
- Chủ dự án đã phê duyệt **ủy quyền phát triển tự chủ từ S02 đến S08** (`Gate A → Gate B → Gate C`, commit, push nhánh tính năng, mở và merge Pull Request vào `main` sau khi kiểm chứng đạt, chỉ dừng xin ý kiến khi gặp điểm nghẽn, thay đổi kiến trúc/yêu cầu lớn hoặc hạng mục thủ công không thể tự thực hiện).
- Bước phát triển kế tiếp là **Session 05 — Quick Snap Interaction**.
