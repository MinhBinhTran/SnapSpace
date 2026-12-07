# Trạng thái dự án SnapSpace

Tài liệu này tổng hợp trạng thái hiện tại của dự án từ các bàn giao đã xác minh, loại bỏ hoàn toàn thông tin cá nhân và chẩn đoán riêng theo máy để phục vụ cộng tác qua GitHub.

## 1. Kết quả nghiệm thu Session 01 (Đã xác nhận)
- **S01 Gate A (Môi trường & Kiến trúc):** PASS. Đã chốt stack Windows 11 x64, .NET 10 LTS, WPF, Win32/DWM, `System.Text.Json`, `xUnit` (`Microsoft.Testing.Platform`).
- **S01 Gate B (Triển khai nền tảng):** PASS. Đã tạo solution `SnapSpace.slnx` với 5 project, manifest `PerMonitorV2` / `asInvoker`, `SingleInstance` (`Mutex`), shell WPF Dark Mode + accent `#849BFF`, và 2/2 unit test đạt ở cả `Debug` và `Release`.
- **S01.1 Window Shell Bugfix:** PASS & đã được chủ dự án nghiệm thu Session 01.
  - Đã khắc phục lỗi **Responsive Resize** trong `MainWindow.xaml` bằng `Viewbox` tỷ lệ `480×140`, giới hạn bề rộng nội dung `640 DIP`, hỗ trợ xuống dòng tiêu đề và cuộn dọc.
  - Build `Debug`/`Release` đạt, 2/2 regression test đạt ở cả hai cấu hình, đo layout WPF ở nhiều kích thước viewport đạt, smoke test Single Instance và `WM_SYSCOMMAND` Maximize/Restore đạt.

## 2. Trạng thái chuyển giao (Migration)
- **M00 (Project Takeover & Context Recovery):** Đã hoàn tất kiểm tra chỉ đọc toàn bộ workspace, cấu trúc solution, manifest, mã nguồn và tài liệu.
- **M01 (Collaborative Development Preparation):** Đã chuẩn hóa tài liệu di động theo đường dẫn tương đối, bổ sung quy tắc cộng tác nhánh/PR trong `AGENTS.md`, tạo `START_HERE.md`, `docs/PROJECT_STATUS.md` và `docs/sessions/S02_GATE_A.md`.

## 3. Trạng thái triển khai hiện tại
- **`SnapSpace.Core` (`net10.0`):** Chứa `LayoutDefaults`, `PhysicalRect`, `FrameOffsets`, `DpiScale` và `WindowModels`. Không phụ thuộc WPF hay Win32.
- **`SnapSpace.Windows` (`net10.0-windows`):** Chứa `SingleInstance`, tầng interop Win32/DWM/DPI x64 (`Win32WindowPlatform` qua `IWindowPlatform`), `WindowDiscoveryService`, `UndoHistory` và `WindowPlacementService`.
- **`SnapSpace.App` (`net10.0-windows`, WPF):** Chứa `app.manifest` (`PerMonitorV2`, `asInvoker`), `App` (quản lý vòng đời `SingleInstance`), `MainWindow` (native chrome, Dark Mode + góc bo DWM qua `NativeWindowAppearance`, preview tĩnh `67:33`), `ShellViewModel`.
- **Tests:** `SnapSpace.Core.Tests` (`11` test cases) và `SnapSpace.Windows.Tests` (`22` test cases, dùng `xunit.v3` 3.2.2 + `Microsoft.Testing.Platform`).

## 4. Kết quả nghiệm thu Session 02 (Core Window Engine)
- **S02 Gate A (Thiết kế kỹ thuật):** PASS ([docs/sessions/S02_DESIGN.md](sessions/S02_DESIGN.md)).
- **S02 Gate B (Triển khai):** PASS. Hoàn tất `Core` geometry/models, Win32/DWM interop, discovery & eligibility, per-edge compensation, placement transaction và Undo stack.
- **S02 Gate C (Kiểm thử):** PASS.
  - `Debug` & `Release`: 0 warnings, 0 errors, `33/33` test đạt (`W01–W10`, `W12–W18` PASS; tích hợp Win32/DWM thực tế đạt sai số từng cạnh visible `<= 1 px`).
  - `W11` (Cross-monitor mixed-DPI): `PASS` ở mức unit/fake; `PENDING` trên phần cứng nhiều màn hình do môi trường kiểm thử hiện tại chỉ có 1 màn hình.
  - Smoke test `SnapSpace.App` Release: PASS.

## 5. Vấn đề đã biết / hoãn xử lý
- **Điều hướng nội dung bằng bàn phím (`Tab`):** Được đánh dấu N/A ở S01 vì shell hiện tại chỉ có nội dung tĩnh; sẽ triển khai đầy đủ ở **S04 — User Interface**.
- **Kiểm thử phần cứng đa màn hình mixed-DPI (`W11`):** Đang `PENDING` trên phần cứng thực; cần xác minh bổ sung khi có cấu hình 2 màn hình khác DPI.
- **NuGet audit offline (`NU1900`):** Khi chạy trong môi trường không có mạng, audit NuGet cảnh báo không tải được service index; vẫn giữ nguyên cấu hình NuGet chuẩn.

## 6. Các phiên đang chờ (Pending Sessions)
Theo [ROADMAP.md](ROADMAP.md):
- **S03 · Layout Engine** *(Tiếp theo — bắt đầu từ Gate A)*
- **S04 · User Interface**
- **S05 · Quick Snap Interaction**
- **S06 · System Integration**
- **S07 · Custom Layout & Presets**
- **S08 · Final Acceptance & Release**

## 7. Yêu cầu nghiệm thu và ủy quyền hiện tại
- Session 01 và Session 02 đã hoàn tất kiểm chứng.
- Chủ dự án đã phê duyệt **ủy quyền phát triển tự chủ từ S02 đến S08** (`Gate A → Gate B → Gate C`, commit, push nhánh tính năng, mở và merge Pull Request vào `main` sau khi kiểm chứng đạt, chỉ dừng xin ý kiến khi gặp điểm nghẽn, thay đổi kiến trúc/yêu cầu lớn hoặc hạng mục thủ công không thể tự thực hiện).
- Bước phát triển kế tiếp là **Session 03 — Layout Engine**.
