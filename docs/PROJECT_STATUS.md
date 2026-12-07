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
- **`SnapSpace.Core` (`net10.0`):** Chứa `LayoutDefaults` (`OuterGapDip = 14`, `InnerGapDip = 12`, `PrimaryPanePercent = 67`, `SecondaryPanePercent = 33`). Không phụ thuộc WPF hay Win32.
- **`SnapSpace.Windows` (`net10.0-windows`):** Chứa `SingleInstance` dùng `Mutex` theo `Local\{applicationId}.{userSid}` và xử lý `AbandonedMutexException`.
- **`SnapSpace.App` (`net10.0-windows`, WPF):** Chứa `app.manifest` (`PerMonitorV2`, `asInvoker`), `App` (quản lý vòng đời `SingleInstance`), `MainWindow` (native chrome, Dark Mode + góc bo DWM qua `NativeWindowAppearance`, preview tĩnh `67:33`), `ShellViewModel`.
- **Tests:** `SnapSpace.Core.Tests` và `SnapSpace.Windows.Tests` (mỗi project 1 test case, dùng `xunit.v3` 3.2.2 + `Microsoft.Testing.Platform`).

## 4. Vấn đề đã biết / hoãn xử lý
- **Điều hướng nội dung bằng bàn phím (`Tab`):** Được đánh dấu N/A ở S01 vì shell hiện tại chỉ có nội dung tĩnh; sẽ triển khai đầy đủ ở **S04 — User Interface**.
- **Triệu chứng Maximize / Restore ban đầu ở Gate C:** Không tái hiện được qua lệnh `WM_SYSCOMMAND` trong S01.1; nếu phát sinh lại khi tương tác thực tế trên cấu hình màn hình/DPI đặc thù, cần ghi nhận thao tác, màn hình, mức scaling và bounds trước/sau để chẩn đoán.
- **NuGet audit offline (`NU1900`):** Khi chạy trong môi trường không có mạng, audit NuGet cảnh báo không tải được service index; vẫn giữ nguyên cấu hình NuGet chuẩn.

## 5. Các phiên đang chờ (Pending Sessions)
Theo [ROADMAP.md](ROADMAP.md):
- **S02 · Core Window Engine** *(Tiếp theo — bắt đầu từ Gate A)*
- **S03 · Layout Engine**
- **S04 · User Interface**
- **S05 · Quick Snap Interaction**
- **S06 · System Integration**
- **S07 · Custom Layout & Presets**
- **S08 · Final Acceptance & Release**

## 6. Yêu cầu nghiệm thu và ủy quyền hiện tại
- Session 01 đã được chủ dự án nghiệm thu và commit nền tảng đã được tạo trên `main`.
- Chủ dự án đã phê duyệt **ủy quyền phát triển tự chủ từ S02 đến S08** (`Gate A → Gate B → Gate C`, commit, push nhánh tính năng, mở và merge Pull Request vào `main` sau khi kiểm chứng đạt, chỉ dừng xin ý kiến khi gặp điểm nghẽn, thay đổi kiến trúc/yêu cầu lớn hoặc hạng mục thủ công không thể tự thực hiện).
- Bước phát triển kế tiếp là **Session 02 — Core Window Engine** bắt đầu từ [docs/sessions/S02_GATE_A.md](sessions/S02_GATE_A.md).
