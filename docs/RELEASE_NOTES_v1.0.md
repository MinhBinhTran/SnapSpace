# SnapSpace v1.0 — Ghi chú phát hành (Release Candidate)

- **Phiên bản:** `1.0.0` (`win-x64`, self-contained, offline)
- **Trạng thái phát hành:** **Release Candidate — Unsigned** (chưa ký chứng thư số Authenticode; chờ chủ dự án hoàn tất nghiệm thu phần cứng & sử dụng thực tế trước khi xuất bản stable release)

## Nội dung chính trong v1.0 (đã ổn định hóa qua S09)
- **Core Window Engine:** Liệt kê & lọc cửa sổ cấp cao, bù viền vô hình DWM từng cạnh (`<= 1 px` trên cửa sổ hỗ trợ), quy đổi DPI `PerMonitorV2`, tuần tự hóa thao tác, xác minh danh tính cửa sổ & hình học khôi phục khi Hoàn tác theo giao dịch, bảo toàn snapshot ngay cả khi hủy hoặc lỗi animation.
- **Layout Engine & 9 bố cục dựng sẵn:** `67:33`, `50:50`, `33:67`, `Ba cột`, `Một lớn, hai nhỏ`, `Bốn cửa sổ`, `Trên / Dưới`, `Toàn vùng có viền`, `Căn giữa`.
- **Custom Layout & Presets:** Tạo, nhân bản, chỉnh sửa, xóa preset tùy chỉnh (1–8 vùng, 14 mẫu cấu trúc), bảo toàn hình học gốc khi lưu không đổi hoặc chỉ đổi tên, lưu ưu tiên theo từng màn hình.
- **Giao diện WPF & Chủ đề:** `Dark` (mặc định, accent `#849BFF`), `Light`, `Theo hệ thống` (tự động cập nhật theo thay đổi giao diện Windows), điều hướng bàn phím và automation labels.
- **Quick Snap Interaction:** `Ctrl+Alt+Space` (`QuickLayoutWindow` lựa chọn tường minh, không tự ý di chuyển cửa sổ khác), `Ctrl+Alt+Z`, `Ctrl+Alt+Left/Right` (cấu hình được phím tắt + phục hồi xung đột), `Shift + kéo` overlay trên từng màn hình (đồng bộ khóa trạng thái, dung sai mixed-DPI, hủy an toàn khi đổi cấu trúc màn hình); bảo toàn Windows Snap gốc.
- **Tích hợp hệ thống & Cài đặt an toàn:** Khay hệ thống Win32, `Start with Windows` (`HKCU` kèm hộp thoại xác nhận ban đầu), lưu cấu hình nguyên tử `.tmp` + `.bak`, thoát sạch khi tắt `CloseToTray` hoặc nhận tín hiệu `--shutdown-running`, installer/uninstaller kiểm tra thư mục an toàn & manifest `.snapspace-install-manifest.json`.

## Số liệu kiểm chứng (S09)
- **Build (`Debug` & `Release`, `-warnaserror`):** `0` cảnh báo, `0` lỗi.
- **Kiểm thử tự động tất định (`-notrait "Category=InteractiveDesktop"`):** `89/89` PASS (`61` Core + `28` Windows) ở cả `Debug` và `Release`.
- **Kiểm thử tương tác Win32 cục bộ (`Category=InteractiveDesktop`):** `1/1` PASS (`90/90` tổng cục bộ).
- **Bảo mật gói phụ thuộc (`dotnet list package --vulnerable --include-transitive`):** `0` gói có lỗ hổng.
- **Hiệu năng tham chiếu từ S08 (Windows 11 x64, 120 DPI, 12 logical cores):** Startup median `729 ms` (max `778 ms`), Idle CPU `0.009%`, Private Memory `99.82 MB`, Working Set `169.67 MB`.

## Gói phát hành ứng viên (`dist/`, sinh bởi `packaging/build-release.ps1`)
| Tệp | Kích thước | SHA-256 |
|---|---:|---|
| `SnapSpace-1.0.0-win-x64-portable.zip` | `63,339,267` bytes | `EF10E00C4232687A70E86D9A16BBF9D9BE77EB3E3E9B6D571F589BEE96AF2254` |
| `SnapSpace-1.0.0-win-x64-installer.zip` | `63,346,473` bytes | `5A0A8BF0893A09BE341A9675F837E6D102891A504C144C419DB455E67833C491` |

## Hạng mục phần cứng / thủ công còn chờ (`PENDING`)
- Kiểm thử phần cứng đa màn hình khác DPI (`W11`, `Q07`), khởi động lại phiên đăng nhập Windows (`I07`) và nghiệm thu sử dụng thực tế hằng ngày trên máy chủ dự án (`R08`).
