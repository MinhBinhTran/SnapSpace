# Bàn giao dự án SnapSpace

**Trạng thái hiện tại:** Đã hoàn tất **S11 — Final Studio Redesign, Tray-Only Runtime & Release Candidate Hardening** trên nhánh `feature/final-studio-runtime` cho **SnapSpace v1.0.0** (`win-x64` self-contained, **Release Candidate — Unsigned**).

## Tóm tắt nâng cấp chính (S11)
- **Kiến trúc Tray-Only thật sự (`SnapSpaceRuntime` + `NativeRuntimeHost`):** Cửa sổ chính `MainWindow` chỉ được khởi tạo khi người dùng mở giao diện; đóng cửa sổ khi bật `CloseToTray` sẽ đóng và giải phóng hoàn toàn cây giao diện WPF (không ẩn cửa sổ), trong khi phím tắt toàn cục, Shift-drag và Undo tiếp tục chạy nền qua native host tối giản và biểu tượng khay hệ thống.
- **Giao diện SnapSpace Studio & 2 bảng màu:** Bố cục Studio (sidebar, live workspace canvas, contextual inspector, layout dock, status footer) hỗ trợ đầy đủ **Blue Steel** (mặc định) và **Cyan Graphite** trên cả chế độ Tối / Sáng / Theo hệ thống, loại bỏ hoàn toàn sắc tím cũ (`#849BFF`).
- **Khắc phục kiểm toán H01–H07:**
  - `packaging/install.ps1` / `uninstall.ps1` / `Uninstall-SnapSpace.cmd`: xác minh quyền sở hữu thư mục, manifest `ownedFiles` schema v2, chống path traversal / reparse point và bảo vệ dữ liệu không thuộc SnapSpace.
  - `QuickLayoutWindow`: luôn làm mới danh sách gán vùng khi mở lại và xác thực đầy đủ `WindowIdentity`.
  - `WindowPlacementService.UndoLastAsync`: bảo toàn toàn bộ snapshot chưa xử lý/khả dụng khi gặp lỗi trước hoặc giữa vòng lặp.
  - `SnapSpaceRuntime.ResolveEffectiveContext` & `DragMoveMonitorService`: dùng ngữ cảnh hồ sơ của đúng màn hình đích, độc lập với lựa chọn trên UI.
  - `DisplayChangeCoordinator` & `SetAutoSwitchDisplayProfiles`: chống callback cũ theo generation và ghim ngay hồ sơ đang chọn khi tắt tự động chuyển.

## Kết quả kiểm thử (S11)
- `Debug` & `Release` builds (`-warnaserror`): `0` cảnh báo, `0` lỗi.
- Kiểm thử tự động tất định (`-notrait "Category=InteractiveDesktop"`): **122/122 PASS** (`66` Core + `56` Windows) ở cả `Debug` và `Release`.
- Kiểm thử tương tác Win32 cục bộ (`-trait "Category=InteractiveDesktop"`): **1/1 PASS** (`123/123` tổng cục bộ).
- Bảo mật phụ thuộc (`dotnet list SnapSpace.slnx package --vulnerable --include-transitive`): **0** gói có lỗ hổng.

## Hạng mục nghiệm thu thực tế còn lại cho chủ dự án (`PENDING`)
1. Kiểm tra trực quan giao diện Studio ở cả **Blue Steel** và **Cyan Graphite** (Dark/Light).
2. Kiểm tra chế độ tray-only thực tế (đóng về khay, Shift-drag / Quick Layout / Undo khi đóng UI, mở lại nhiều lần, Thoát).
3. Kiểm chứng chuyển đổi màn hình vật lý (`120 Hz` Laptop Only ↔ External Only ↔ Extended ↔ Duplicate, sleep/wake, lid) và khởi động cùng Windows (`I07`).
4. Phê duyệt giấy phép (`LICENSE`) và ký số Authenticode trước khi phát hành Stable Release.
