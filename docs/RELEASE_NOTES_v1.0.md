# SnapSpace v1.0 — Ghi chú phát hành (Release Candidate)

- **Phiên bản:** `1.0.0` (`win-x64`, self-contained, offline)
- **Trạng thái phát hành:** **Release Candidate — Unsigned** (chưa ký chứng thư số Authenticode; chờ chủ dự án hoàn tất nghiệm thu phần cứng & sử dụng thực tế trước khi xuất bản stable release)

## Nội dung chính trong v1.0 (đã ổn định hóa qua S09, S09.1 & S10)
- **Core Window Engine:** Liệt kê & lọc cửa sổ cấp cao, bù viền vô hình DWM từng cạnh (`<= 1 px` trên cửa sổ hỗ trợ), quy đổi DPI `PerMonitorV2`, tuần tự hóa thao tác, xác minh danh tính cửa sổ & hình học khôi phục khi Hoàn tác theo giao dịch, bảo toàn snapshot ngay cả khi hủy hoặc lỗi animation.
- **Adaptive Display Profiles (S10):** Tự động nhận diện cấu trúc màn hình (`Laptop Only`, `External Monitor Only`, `Dual Display (Extended)`, `Duplicated`, `Multi-Monitor`), định danh màn hình ổn định qua kết nối lại, lưu bố cục / khoảng cách / hoạt ảnh độc lập theo từng hồ sơ & từng màn hình (Schema v2 di chuyển không phá hủy từ v1), hỗ trợ chuyển thủ công hoặc tắt tự động chuyển, thông báo khay hệ thống tùy chọn, và không tự ý di chuyển cửa sổ khi đổi hồ sơ.
- **Hoạt ảnh tần số quét cao & đặt đồng bộ theo lô (S09.1 + S10):** Tự động phát hiện tần số quét từng màn hình (`60–240 Hz`, fallback `60 Hz`), nhịp cập nhật độc lập giữa các màn hình khác tần số quét, nội suy cubic ease-out theo `Stopwatch` + `CREATE_WAITABLE_TIMER_HIGH_RESOLUTION` trong `120–180 ms`, bỏ qua khung trễ hạn và fallback an toàn khi cửa sổ ngoài phản hồi chậm.
- **Layout Engine & Custom Presets:** 9 bố cục dựng sẵn + tạo/nhân bản/sửa/xóa preset tùy chỉnh (1–8 vùng, 14 mẫu cấu trúc), bảo toàn hình học gốc khi lưu không đổi hoặc chỉ đổi tên.
- **Giao diện WPF, Thanh cuộn & Chủ đề:** `Dark` (mặc định, accent `#849BFF`), `Light`, `Theo hệ thống` (tự động cập nhật theo thay đổi giao diện Windows), sửa triệt để cuộn chuột trên danh sách bố cục, `ScrollBar` theo theme, đóng băng brush và tối ưu `LayoutPreviewControl`.
- **Quick Snap Interaction:** `Ctrl+Alt+Space` (`QuickLayoutWindow` lựa chọn tường minh), `Ctrl+Alt+Z`, `Ctrl+Alt+Left/Right` (cấu hình được phím tắt + phục hồi xung đột), `Shift + kéo` overlay; bảo toàn Windows Snap gốc.
- **Tích hợp hệ thống & Cài đặt an toàn:** Khay hệ thống Win32, `Start with Windows` (`HKCU` kèm hộp thoại xác nhận ban đầu), lưu cấu hình nguyên tử `.tmp` + `.bak`, thoát sạch khi tắt `CloseToTray` hoặc `--shutdown-running`, installer/uninstaller kiểm tra thư mục an toàn & manifest.

## Số liệu kiểm chứng (S10)
- **Build (`Debug` & `Release`, `-warnaserror`):** `0` cảnh báo, `0` lỗi.
- **Kiểm thử tự động tất định (`-notrait "Category=InteractiveDesktop"`):** `114/114` PASS (`66` Core + `48` Windows) ở cả `Debug` và `Release`.
- **Kiểm thử tương tác Win32 cục bộ (`Category=InteractiveDesktop`):** `1/1` PASS (`115/115` tổng cục bộ).
- **Bảo mật gói phụ thuộc (`dotnet list package --vulnerable --include-transitive`):** `0` gói có lỗ hổng.
- **Hiệu năng tham chiếu từ S08 (Windows 11 x64, 120 DPI, 12 logical cores):** Startup median `729 ms` (max `778 ms`), Idle CPU `0.009%`, Private Memory `99.82 MB`, Working Set `169.67 MB`.

## Hạng mục phần cứng / thủ công còn chờ (`PENDING`)
- Chuyển đổi màn hình vật lý thực tế (`Laptop Only 120 Hz` ↔ `External Only` ↔ `Extended` ↔ `Duplicate`, đóng/mở nắp, sleep/wake), nghiệm thu trực quan ở `120 Hz`, đa màn hình khác DPI (`W11`, `Q07`), khởi động lại phiên đăng nhập Windows (`I07`) và sử dụng hằng ngày (`R08`).
