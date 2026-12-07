# Bàn giao dự án SnapSpace

**Trạng thái hiện tại:** Session 01 (`S01 Project Foundation` và `S01.1 Window Shell Bugfix`) đã được chủ dự án nghiệm thu. Quá trình chuyển giao sang môi trường cộng tác GitHub (`M00` và `M01`) đã hoàn tất phần chuẩn bị tài liệu. Session 02 chưa bắt đầu.

## Tóm tắt nền tảng hiện có
- Solution `SnapSpace.slnx` gồm `SnapSpace.Core` (`net10.0`), `SnapSpace.Windows` (`net10.0-windows`), `SnapSpace.App` (WPF `net10.0-windows`) và 2 project test xUnit (`Microsoft.Testing.Platform`).
- Shell WPF dùng native Windows chrome, Dark Mode mặc định, góc bo Windows 11, accent `#849BFF`, manifest `PerMonitorV2` / `asInvoker`, Single Instance qua `Mutex`, và preview tĩnh `67:33` co giãn đồng tỷ lệ qua `Viewbox`.

## Bước tiếp theo
1. Đọc [START_HERE.md](START_HERE.md) và [docs/PROJECT_STATUS.md](docs/PROJECT_STATUS.md).
2. Thực hiện **Session 02 — Gate A** theo tài liệu thiết kế tại [docs/sessions/S02_GATE_A.md](docs/sessions/S02_GATE_A.md) cho **Core Window Engine**.
3. Theo ủy quyền tự chủ `S02`–`S08`, tạo nhánh `feature/s02-window-engine` từ `main` để triển khai Gate B, kiểm chứng Gate C và mở/merge Pull Request vào `main` sau khi mọi kiểm tra đạt (`PASS`), trừ khi phát sinh điểm nghẽn hoặc thay đổi lớn cần ý kiến chủ dự án.
