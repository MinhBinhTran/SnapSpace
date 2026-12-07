# Session 03 — Thiết kế kỹ thuật Layout Engine (Gate A)

## 1. Mục tiêu và ranh giới kiến trúc
Thiết kế **Layout Engine** thuần túy trong `SnapSpace.Core` (`net10.0`, không phụ thuộc WPF/Win32) và lớp điều phối áp dụng vào cửa sổ thực trong `SnapSpace.Windows` (`LayoutApplicationService`).

## 2. Mô hình cây bố cục (`LayoutNode`) & 9 bố cục dựng sẵn
- **Mô hình cây đệ quy:**
  - `LeafLayoutNode(string? Label)`: vùng đích cuối cùng.
  - `SplitLayoutNode(SplitOrientation Orientation, IReadOnlyList<SplitBranch> Branches)`: chia theo cột (`Columns`) hoặc hàng (`Rows`) với trọng số nguyên dương `Weight > 0`.
  - `CenteredLayoutNode(int WidthPercent, int HeightPercent, LayoutNode Child)`: căn giữa vùng con theo phần trăm (`20..100`).
- **9 bố cục dựng sẵn (`BuiltInLayouts`):**
  1. `split-50` — `50:50`
  2. `split-67` — `67:33` *(Mặc định)*
  3. `split-33` — `33:67`
  4. `three-columns` — `Ba cột` (1:1:1)
  5. `main-and-two` — `Một lớn, hai nhỏ` (trái 67%, phải 33% chia trên/dưới 50:50)
  6. `grid-2x2` — `Bốn cửa sổ` (2 hàng x 2 cột)
  7. `top-bottom` — `Trên / Dưới` (50:50)
  8. `full-inset` — `Toàn vùng có viền` (1 vùng toàn vùng khả dụng)
  9. `centered` — `Căn giữa` (70% rộng, 90% cao)

## 3. Giới hạn gap, quy đổi DPI & làm tròn deterministic
- **Giới hạn (`LayoutGapLimits`):** `OuterGapDip` trong `[0..64]`, `InnerGapDip` trong `[0..48]`, kích thước tối thiểu mỗi vùng `MinZoneDimensionPx = 40`, tối đa `MaxZones = 8`.
- **Quy đổi DPI:** Quy đổi **một lần** tại biên màn hình đích (`DpiScale.ScaleX/Y`).
- **Phân chia khoảng trống & làm tròn:**
  - Vùng khả dụng sau outer gap: `[rcWork.Left + outerX, rcWork.Top + outerY, rcWork.Right - outerX, rcWork.Bottom - outerY]`.
  - Với `N` nhánh theo một trục, phần có thể chia là `partitionSpan = span - (N - 1) * innerPx`.
  - Tính ranh giới tích lũy bằng số nguyên làm tròn gần nhất, hòa làm tròn ra xa số 0: `RoundAwayFromZero(partitionSpan * cumWeight, totalWeight)`. Nhánh cuối nhận phần còn lại chính xác, đảm bảo **0 pixel mất mát**, **0 chồng lấn**, và khớp chính xác ví dụ chuẩn `2560×1400` (`67:33`, 96 DPI, `14/12` → `(14,14,1702,1386)` và `(1714,14,2546,1386)`).
- **Hợp đồng Preview chung:** Mỗi `LayoutZone` xuất đồng thời `PhysicalRect Bounds` và `NormalizedRect NormalizedBounds` theo cùng `WorkArea` để UI preview dùng chung một nguồn chân lý.

## 4. Ràng buộc gán cửa sổ & giao dịch (`LayoutApplicationService`)
- Một cửa sổ tối đa 1 vùng, một vùng tối đa 1 cửa sổ trong một lần `Apply`.
- Cho phép để trống vùng khi số cửa sổ ít hơn số vùng; không tự mở app mới và không di chuyển cửa sổ ngoài danh sách được gán.
- Từ chối gán trùng cửa sổ hoặc chỉ số vùng ngoài phạm vi trước khi chạm vào bất kỳ cửa sổ nào.
