# Session 05 — Thiết kế kỹ thuật Quick Snap Interaction (Gate A)

## 1. Mục tiêu và nguyên tắc an toàn
- Triển khai phím tắt toàn cục (`RegisterHotKey`), hộp thoại `Quick Layout` (`Ctrl+Alt+Space`), phím tắt `Hoàn tác` (`Ctrl+Alt+Z`), đưa cửa sổ hiện hành vào vùng trái/phải (`Ctrl+Alt+Left/Right`), và kéo thả `Shift + drag` vào overlay vùng trên từng màn hình.
- **Bảo toàn Windows Snap:** Không ghi đè `Win+Arrow`, `Win+Z`, `Alt+F4`; không cài global low-level keyboard hook (`WH_KEYBOARD_LL`); kéo cửa sổ bình thường không giữ `Shift` phải giữ nguyên hành vi Windows Snap gốc.

## 2. Kiến trúc & Thành phần
- **`SnapSpace.Core/Interaction/`:**
  - `HotkeyModels.cs`: `HotkeyAction`, `HotkeyModifiers`, `HotkeyGesture` (kiểm tra hợp lệ, chặn phím hệ thống dành riêng), `HotkeyDefaults`, `HotkeyRegistrationResult`.
  - `DragSessionStateMachine.cs`: máy trạng thái thuần điều khiển phiên kéo: phân biệt di chuyển (`move`) và đổi kích thước (`resize`), hủy vĩnh viễn phiên kéo khi `Esc` hoặc đổi kích thước, hủy overlay khi nhả `Shift`, hủy khi cửa sổ bị đóng hoặc đổi topology màn hình, tính hit-test con trỏ theo `ComputedLayout.Zones`.
- **`SnapSpace.Windows/Interaction/`:**
  - `GlobalHotkeyService.cs`: quản lý `RegisterHotKey` / `UnregisterHotKey` với ID ổn định (`1001..1004`), `MOD_NOREPEAT`, phát hiện trùng phím và khôi phục phím hợp lệ trước đó khi xung đột (`ERROR_HOTKEY_ALREADY_REGISTERED = 1409`).
  - `ForegroundSnapService.cs`: lấy cửa sổ foreground trước khi popup chiếm focus, kiểm tra hợp lệ và đặt vào vùng trái nhất / phải nhất của bố cục hiện hành qua `WindowPlacementService`.
  - `DragMoveMonitorService.cs`: dùng `SetWinEventHook` out-of-context (`EVENT_SYSTEM_MOVESIZESTART`, `EVENT_SYSTEM_MOVESIZEEND`, `EVENT_OBJECT_DESTROY`, `WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS`), giữ delegate sống đến khi `UnhookWinEvent`, không polling khi idle.
- **`SnapSpace.App/Windows/`:**
  - `ZoneOverlayWindow`: cửa sổ trong suốt không kích hoạt (`WS_EX_NOACTIVATE | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW`), đặt chính xác theo `WorkArea` vật lý của màn hình chứa con trỏ.
  - `QuickLayoutWindow`: popup gọn nhẹ chọn nhanh bố cục bằng phím số `1–9` hoặc mũi tên + `Enter`, `Esc` để đóng và trả focus về cửa sổ trước đó.
