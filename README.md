# SnapSpace

SnapSpace là tiện ích Windows 11 sắp xếp cửa sổ ứng dụng vào bố cục có khoảng cách. Ưu tiên thao tác nhanh, tài nguyên thấp và giữ Windows Snap.

## Chạy bản nền tảng

Cần Windows 11 x64 và .NET 10 SDK có hỗ trợ WPF. Chạy tại thư mục gốc dự án.

```powershell
dotnet restore SnapSpace.slnx
dotnet build SnapSpace.slnx -c Debug --no-restore
dotnet test --solution SnapSpace.slnx -c Debug --no-build
dotnet run --project src/SnapSpace.App --no-build
```

Solution dùng SLNX, định dạng XML được .NET SDK 10 hỗ trợ. Shell hiện hiển thị bản xem trước 67:33 và thực thi Single Instance. Ứng dụng dùng quyền người dùng thông thường. Project ứng dụng chỉ cần các thư viện nền tảng .NET và WPF khi chạy. Máy phát triển cần truy cập NuGet hoặc có sẵn gói xUnit trong cache để restore.

Xem [bàn giao](HANDOFF.md), [baseline](docs/PROJECT_BASELINE.md), [kiến trúc](docs/ARCHITECTURE.md) và [roadmap](docs/ROADMAP.md).
