# START HERE — Hướng dẫn bắt đầu với SnapSpace

## 1. Mục tiêu dự án
**SnapSpace** là tiện ích desktop Windows 11 x64 nhẹ, giúp sắp xếp các cửa sổ ứng dụng hiện có vào các bố cục cấu hình được (mặc định `67:33`), giữ khoảng cách nhìn thấy giữa các cửa sổ (`InnerGapDip = 12`) và cạnh vùng làm việc màn hình (`OuterGapDip = 14`), đồng thời bảo toàn **Windows Snap** gốc.

Ưu tiên phát triển: **Simple First — Quality First — Fast Interaction — Lightweight Runtime**.

## 2. Công cụ phát triển cần thiết
- **Hệ điều hành:** Windows 11 x64.
- **SDK & Runtime:** .NET 10 SDK (có hỗ trợ WPF / `Microsoft.WindowsDesktop.App`).
- **Quản lý phiên bản:** Git.
- **IDE / Trình soạn thảo:** Visual Studio, VS Code, hoặc môi trường làm việc hỗ trợ C# / `.slnx` / WPF.
- **Truy cập NuGet:** Cần truy cập `nuget.org` hoặc cache cục bộ có sẵn gói `xunit.v3` (`3.2.2`) để restore project test.

## 3. Clone và mở repository
Thực hiện tại thư mục làm việc tùy chọn trên máy của bạn (luôn xác định thư mục gốc repository chứa `SnapSpace.slnx` làm workspace):

```powershell
git clone <repository-url>
cd SnapSpace
```

Mở solution `SnapSpace.slnx` bằng IDE hoặc thao tác trực tiếp qua `dotnet` CLI tại thư mục gốc repository.

## 4. Lệnh build và test
Chạy tại thư mục gốc repository:

```powershell
# Khôi phục gói phụ thuộc
dotnet restore SnapSpace.slnx

# Build Debug & Release
dotnet build SnapSpace.slnx -c Debug --no-restore
dotnet build SnapSpace.slnx -c Release --no-restore

# Chạy unit test (xUnit + Microsoft.Testing.Platform)
dotnet test --solution SnapSpace.slnx -c Debug --no-build
dotnet test --solution SnapSpace.slnx -c Release --no-build

# Chạy ứng dụng shell
dotnet run --project src/SnapSpace.App -c Release --no-build
```

> Lưu ý: Trong một số môi trường sandbox hạn chế named-pipe IPC, `dotnet test --solution` có thể cần chạy ngoài sandbox hoặc chạy trực tiếp tệp DLL test trong `tests/*/bin/`.

## 5. Thứ tự đọc bắt buộc
Trước khi đề xuất thiết kế hoặc sửa mã nguồn, nhà phát triển và AI coding agent cần đọc theo thứ tự:
1. [AGENTS.md](AGENTS.md) — Quy tắc làm việc, ranh giới kiến trúc và quy trình cộng tác GitHub.
2. [START_HERE.md](START_HERE.md) — Tài liệu khởi đầu này.
3. [docs/PROJECT_STATUS.md](docs/PROJECT_STATUS.md) — Trạng thái nghiệm thu, tồn đọng và các phiên kế tiếp.
4. [HANDOFF.md](HANDOFF.md) — Tóm tắt bàn giao gần nhất.
5. [docs/PROJECT_BASELINE.md](docs/PROJECT_BASELINE.md) — Baseline sản phẩm và mục tiêu benchmark.
6. [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) — Kiến trúc project, biên DPI và vòng đời.
7. [docs/ROADMAP.md](docs/ROADMAP.md) — Lộ trình 8 phiên (`S01`–`S08`).
8. Tài liệu phiên hiện tại: [docs/sessions/S02_GATE_A.md](docs/sessions/S02_GATE_A.md).

## 6. Quy trình làm việc với AI Agent
- **Ủy quyền tự chủ S02–S08:** Nhà phát triển và AI agent được phép tự chủ hoàn thành `Gate A` (Kiểm tra & thiết kế kỹ thuật) → `Gate B` (Triển khai trên nhánh tính năng) → `Gate C` (Kiểm thử & nghiệm thu), tạo commit, push nhánh tính năng, mở Pull Request và merge vào `main` sau khi mọi kiểm chứng đạt (`PASS`).
- **Điều kiện dừng:** Dừng và xin ý kiến chủ dự án khi gặp điểm nghẽn chưa giải quyết được, thay đổi kiến trúc lớn, thay đổi yêu cầu sản phẩm, hoặc hạng mục nghiệm thu thủ công không thể tự thực hiện. Không bịa đặt kết quả test hoặc nghiệm thu.
- **Nhánh & Bảo vệ repository:** Không commit mã triển khai trực tiếp lên `main`, không sửa branch protection / permissions / `CODEOWNERS`, và không bao giờ `force push` hay xóa `main`.
- **Bàn giao an toàn:** Ghi báo cáo chi tiết cục bộ vào `report/` (đã được `.gitignore` bỏ qua) và chỉ đưa thông tin đã làm sạch vào tài liệu theo dõi bởi Git (`HANDOFF.md`, `docs/PROJECT_STATUS.md`).

## 7. Phiên hiện tại và hành động tiếp theo
- **Phiên đã hoàn tất:** Session 01 (`S01 Project Foundation` và `S01.1 Window Shell Bugfix`) đã được chủ dự án nghiệm thu.
- **Chuẩn bị cộng tác:** `M00` (Takeover) và `M01` (Collaboration Preparation) đã hoàn tất tài liệu; ủy quyền tự chủ `S02`–`S08` đã được kích hoạt.
- **Phiên tiếp theo:** **Session 02 — Core Window Engine (Gate A → Gate B → Gate C)**.
- **Hành động tiếp theo:** Thực hiện thiết kế kỹ thuật theo [docs/sessions/S02_GATE_A.md](docs/sessions/S02_GATE_A.md), sau đó tạo nhánh `feature/s02-window-engine` để triển khai Gate B, kiểm chứng Gate C và mở/merge Pull Request vào `main` khi đạt toàn bộ tiêu chí.
