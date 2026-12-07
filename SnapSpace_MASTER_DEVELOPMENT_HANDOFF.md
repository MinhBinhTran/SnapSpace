# SnapSpace — Master Development & Acceptance Handbook

**Version:** 1.0 · 07/12/2026  
**Project owner:** MinhBinhTran  
**Repository:** https://github.com/MinhBinhTran/SnapSpace  
**Audience:** Incoming developer and AI coding agent (Antigravity/Codex or equivalent)  
**Language:** English source code and identifiers; Vietnamese UI, handoffs and user instructions.

> **Cập nhật ủy quyền tự chủ (S02–S08):** Chủ dự án (`MinhBinhTran`) đã phê duyệt phát triển tự chủ từ **S02 đến S08** (bao gồm thiết kế kỹ thuật, triển khai, kiểm thử, commit, push nhánh tính năng, mở Pull Request và merge các thay đổi đã kiểm chứng). Không còn yêu cầu chờ phê duyệt bắt buộc của chủ dự án giữa từng gate hoặc từng phiên; quy định này thay thế các yêu cầu dừng chờ duyệt mâu thuẫn ở các mục §0, §2, §7, §9 và §12 của tài liệu này. Toàn bộ yêu cầu chức năng, kiến trúc, tiêu chuẩn chất lượng, kiểm thử, tiêu chí nghiệm thu, quy tắc bảo vệ `CODEOWNERS`/quyền repository, cấm `force push`/xóa `main`, và điều kiện dừng xin ý kiến khi gặp điểm nghẽn chưa giải quyết được, thay đổi yêu cầu/kiến trúc lớn hoặc hạng mục nghiệm thu thủ công không thể tự thực hiện vẫn được giữ nguyên.

> Đây là tài liệu bàn giao tổng thể, có thể sử dụng độc lập để phát triển từ nền tảng S01 đến bản phát hành v1.0. Không phải báo cáo xác nhận các tính năng S02–S08 đã được thực hiện. Các quyết định ghi là **đề xuất** phải được xác minh/chấp thuận khi thiết kế Gate A, không được tự coi là yêu cầu đã nghiệm thu. Không tự động ghi đè các thay đổi mới hơn đã được owner phê duyệt.

## 0. START HERE — Hướng dẫn cho developer và agent

1. Cài Git, .NET 10 SDK và môi trường Windows 11 x64. Dùng Antigravity hoặc IDE có terminal; không bắt buộc Visual Studio nếu CLI hoạt động.
2. Clone repository; đăng nhập GitHub bằng tài khoản collaborator của chính mình nếu cần push. Không dùng tài khoản/token của owner.
3. Mở thư mục clone trong Antigravity. Đưa toàn bộ tài liệu này cho agent; nên đặt tài liệu tại root với tên `MASTER_DEVELOPMENT_HANDOFF.md` nếu owner chấp thuận. Đọc `AGENTS.md`, `README.md`, `HANDOFF.md`, `docs/PROJECT_BASELINE.md`, `docs/ARCHITECTURE.md`, `docs/ROADMAP.md` và các tài liệu trạng thái mới hơn nếu tồn tại.
4. Kiểm tra trạng thái Git, SDK, dependency, build/test; đối chiếu chức năng thực tế với tài liệu. Không khởi tạo lại project hoặc bỏ thay đổi đang có. Không giả định máy mới có cùng đường dẫn, DPI, thiết bị hay cache NuGet với máy cũ.
5. Bắt đầu S02 Gate A (hoặc gate đầu tiên chưa hoàn tất theo bằng chứng mới nhất). Lập kế hoạch, gửi handoff, chờ owner duyệt; sau đó mới triển khai Gate B. Lặp quy trình đến S08. Owner nghiệm thu và phê duyệt merge. Developer có thể điều phối toàn bộ việc thực hiện bằng tài liệu này, không cần ChatGPT cung cấp prompt mới mỗi phiên.

### Prompt duy nhất để khởi động agent

```text
You are the incoming engineering agent for SnapSpace. Read this entire MASTER_DEVELOPMENT_HANDOFF.md and the repository's existing instructions and latest accepted handoff. Continue the existing project, not a new project. Detect the local workspace. Verify Git and environment. Identify the first unfinished session and gate using actual evidence. Begin that Gate A only; prepare the required design, test plan and handoff in Vietnamese. Do not implement or commit until the owner approves the appropriate gate. Follow the roadmap, scope boundaries, safety rules, collaboration rules, acceptance matrix and Graceful Stop in this handbook. Use documented Windows APIs. Never modify CODEOWNERS or bypass repository protections. Distinguish actual verified results from inherited results and assumptions. At each approved continuation, complete only the authorized gate and stop with an actionable handoff. Do not request repeated information already available in the repository or this handbook.
```

Prompt tiếp tục sau khi owner duyệt một gate: `Proceed with approved Sxx Gate B according to the latest approved design and this handbook. Preserve scope, run verification, produce handoff, and stop.` Thay Sxx và Gate cho phù hợp. Agent phải nêu rõ xung đột nếu có.

## 1. Mục tiêu, phạm vi và trạng thái bàn giao

### 1.1 Mục tiêu

SnapSpace là tiện ích Windows giúp đặt các cửa sổ ứng dụng khác vào bố cục với khoảng trống nhìn thấy giữa chúng và mép vùng làm việc màn hình, để hình nền vẫn lộ ra. Ví dụ chính: trình duyệt chiếm 67% chiều rộng bên trái, ứng dụng thứ hai chiếm 33% bên phải; cả hai cách cạnh và nhau một khoảng đều. Không nhúng nội dung ứng dụng, không thay shell Windows, không vô hiệu hóa Windows Snap.

Ưu tiên: **Simple First — Quality First — Fast Interaction — Lightweight Runtime**. Tập trung trải nghiệm thực tế, không xây dựng một framework quản lý cửa sổ cồng kềnh.

### 1.2 Baseline đã xác nhận

| Yêu cầu | Giá trị |
|---|---|
| Nền tảng | Windows 11 x64, C#, .NET 10 LTS, WPF |
| UI | Dark mặc định, góc bo Windows 11 khi hệ thống hỗ trợ, accent #849BFF |
| Outer Gap | 14 DIP mặc định; điều chỉnh được |
| Inner Gap | 12 DIP mặc định; điều chỉnh được |
| Layout mặc định | 67:33 |
| Tích hợp | System Tray, Startup with Windows, Undo, animation đều là yêu cầu được bật mặc định khi chức năng tương ứng hoàn tất |
| Windows Snap | Giữ nguyên phím tắt và hành vi gốc ngoài thao tác SnapSpace chủ động |
| Quyền | asInvoker, không yêu cầu quyền admin khi sử dụng thông thường |
| DPI | PerMonitorV2, tính gap theo DIP 96 DPI, chuyển sang pixel vật lý ở màn hình đích |
| Dữ liệu | Offline; System.Text.Json; dữ liệu cá nhân lưu %LOCALAPPDATA%/SnapSpace |
| Kiểm thử | xUnit v3 + Microsoft.Testing.Platform hiện có |

Không nằm trong v1.0: cloud sync, AI runtime, tài khoản, telemetry, remote control, service nền riêng, tự động sắp xếp mọi cửa sổ lúc startup. Không tự phát triển quản lý virtual desktop, macro, tiling liên tục hoặc hook toàn bộ bàn phím nếu chưa có yêu cầu mới. Preset lưu bố cục, không mặc định lưu/khởi chạy một nhóm ứng dụng; workspace theo ứng dụng là hướng mở rộng cần owner duyệt riêng.

### 1.3 Trạng thái đã có

- S01 Gate A/B hoàn tất theo các báo cáo Codex. Solution `SnapSpace.slnx`, 5 project, shell WPF tĩnh, Single Instance mutex, manifest, LayoutDefaults, 2 test nền tảng.
- S01.1 sửa responsive preview: Viewbox 480×140, max content width 640 DIP, min window 320×260 DIP, wrap và cuộn dọc; native chrome, CanResize, SizeToContent Manual. Nguyên nhân lỗi Maximize/Restore ban đầu không tái hiện được qua Windows API, không được tuyên bố đã tìm được root cause.
- M00 Antigravity Takeover hoàn tất: chỉ đọc, xác nhận cấu trúc và tài liệu, không chạy lại build/test.
- Owner đã xác nhận 8/8 manual acceptance sau chuyển giao: Maximize/Restore, double-click title bar, Win shortcuts, system menu, responsive resize, Windows Snap, Single Instance, close/reopen đều PASS. Các hạng mục startup, dark/accent, tiếng Việt, preview 67:33, rounded corners, minimize cũng từng PASS. Content keyboard focus N/A tại S01 (shell tĩnh), thực hiện ở S04.
- Debug/Release build và 2/2 regression tests mỗi cấu hình PASS theo báo cáo S01.1; không phải kết quả build trên máy developer mới.
- Deferred: NU1900 (audit không truy cập feed), sandbox named-pipe IPC test host, mixed-DPI hardware verification. Không tắt audit hoặc security controls để có PASS giả.
- Repository GitHub đã được owner đưa vào sử dụng cộng tác; owner đã thêm collaborator và thiết lập bảo vệ main/CODEOWNERS theo cuộc trao đổi. **Không có xác minh trực tiếp từ server trong tài liệu này về commit hash, rule đã lưu, remote, HEAD hoặc trạng thái hiện tại của main.** Kiểm tra lại trước khi làm. M00 lúc đó chưa có HEAD commit; không lấy trạng thái cũ làm trạng thái hiện tại.
- S02–S08 chưa có bằng chứng hoàn thành trong hồ sơ bàn giao này.

### 1.4 Căn cứ tài liệu

Các báo cáo gốc: `S01_GATE_A_ENVIRONMENT_HANDOFF.md`, `S01_GATE_B_IMPLEMENTATION_HANDOFF.md`, `S01_1_WINDOW_SHELL_BUGFIX_HANDOFF.md`, `M00_ANTIGRAVITY_TAKEOVER_HANDOFF.md`; cùng kết quả nghiệm thu 8/8 của owner và roadmap đã thống nhất. Báo cáo chi tiết nằm trong report/ được Git ignore, có thể không có trên máy clone. Các phần thiết kế chi tiết, test matrix, chính sách kết quả và UX bên dưới là đặc tả triển khai đề xuất bổ sung; cần Gate A đối chiếu với code, tài liệu Microsoft và giới hạn thực tế.

## 2. Thiết lập môi trường và Git

```powershell
git clone https://github.com/MinhBinhTran/SnapSpace.git
cd SnapSpace
git remote -v
git status --short --branch
git log -1 --oneline
dotnet --info
dotnet --list-sdks
dotnet --list-runtimes
```

Nếu clone đã tồn tại, dùng nó, không clone đè. Chạy `git fetch origin`, kiểm tra working tree sạch trước khi chuyển nhánh. Với mỗi phiên mới đã được phép, tạo feature branch từ main mới nhất; nếu nhánh remote đã tồn tại, checkout tracking branch thay vì tạo lại. Ví dụ:

```powershell
git switch main
git pull --ff-only origin main
git switch -c feature/s02-window-engine
```

Không chạy lệnh chuyển nhánh khi có công việc chưa lưu. Không dùng `reset --hard`, `clean -fd`, force push, sửa lịch sử chung, hoặc xóa branch của người khác. Không commit source ngoài scope; không sửa `.github/CODEOWNERS`, branch protections, rulesets, repository permissions. Không tự merge PR. Owner có quyền quyết định merge. Nếu CODEOWNERS đang dùng `* @MinhBinhTran`, mọi thay đổi thuộc owner; developer không được thay đổi quy tắc này.

Build/test từ root (giữ lệnh phù hợp với global.json/Microsoft.Testing.Platform hiện có):

```powershell
dotnet restore SnapSpace.slnx -m:1
dotnet build SnapSpace.slnx -c Debug --no-restore -m:1 -p:UseSharedCompilation=false
dotnet test --solution SnapSpace.slnx -c Debug --no-build
dotnet build SnapSpace.slnx -c Release --no-restore -m:1 -p:UseSharedCompilation=false
dotnet test --solution SnapSpace.slnx -c Release --no-build
dotnet run --project src/SnapSpace.App -c Release --no-build
```

`--no-restore` chỉ bỏ qua restore, không phải restore offline. Chỉ dùng khi dependency đã restore. SDK máy cũ 10.0.404, runtime 10.0.15 theo M00; kiểm tra SDK thật trên máy mới, không sửa global.json tùy tiện. Nếu test host bị chặn IPC, báo đúng lỗi, xin quyền chạy test hẹp hoặc chạy trực tiếp test assembly theo runner thực tế; không coi test chưa chạy là PASS. Nếu build báo apphost đang bị khóa, đóng **instance SnapSpace do developer mở** trước khi thử lại. Không kill tiến trình không liên quan. Không tự nâng dependency hoặc tắt NuGet Audit để xử lý NU1900.

### Git/PR workflow

- Gate A: chỉ đọc và tạo report local; không sửa production, Git metadata, system settings. Branch chuẩn bị do developer thực hiện theo quyền owner đã cấp, trước Gate A nếu cần.
- Gate B: triển khai đúng thiết kế đã duyệt; commit trên feature branch sau kiểm tra staged diff và được phép commit. Có thể tạo các commit nhỏ, dễ review.
- Gate C: build/test, chạy thử, gửi báo cáo và PR. Owner checkout branch/PR, nghiệm thu thủ công rồi approve; nếu sửa code sau review, cần nghiệm thu lại phần ảnh hưởng.
- PR title ví dụ `feat: implement S02 core window engine`; body có mục tiêu, phạm vi, files, test results, known limitations, manual steps, screenshots nếu có. Dùng draft PR nếu đang dở và owner cho phép.
- Chỉ push nhánh feature sau khi được phép. Lệnh điển hình: `git status --short`, `git diff --check`, `git add <reviewed-files>`, `git diff --cached --stat`, `git diff --cached --check`, `git commit -m "..."`, `git push -u origin feature/s02-window-engine`. Không stage secrets, output hoặc báo cáo raw.
- report/ giữ ignored. Bàn giao report trực tiếp qua file cho owner; ghi tóm tắt sạch vào HANDOFF.md và docs/PROJECT_STATUS.md nếu được phép. Không coi report local là tài liệu có sẵn trên máy khác.
- Chỉ bắt đầu phiên sau khi owner chốt phiên trước và xác nhận base branch/commit. Không bypass owner approval, kể cả khi agent có quyền GitHub.

## 3. Kiến trúc

```text
src/SnapSpace.Core             net10.0          pure models, layout math, validation
src/SnapSpace.Windows          net10.0-windows  Win32/DWM, discovery, DPI, placement, hooks
src/SnapSpace.App              net10.0-windows  WPF shell, MVVM, composition, UI lifecycle
tests/SnapSpace.Core.Tests                       deterministic core tests
tests/SnapSpace.Windows.Tests                    interop/orchestration tests
```

Dependencies: Core không tham chiếu Windows/App/WPF. Windows tham chiếu Core. App tham chiếu Core và Windows. Không circular dependency. Giữ tên project và solution đã có. Các tên service/model nêu sau là đề xuất, không ép buộc tạo interface cho mọi class. Chỉ dùng abstraction khi giúp cô lập native APIs hoặc test deterministic. Dùng interop P/Invoke có signature, struct layout, marshalling, error capture đúng kiến trúc x64. Không phụ thuộc vào undocumented APIs để quản lý cửa sổ. Giữ `NativeWindowAppearance` hiện có nếu không có lý do thay đổi.

Thiết kế luồng: User input → lựa chọn layout/window → pure layout geometry → target visible rectangles → Windows placement transaction → verification/outcomes → UI/Undo. Settings và preset là dữ liệu, không chứa HWND persistent. Toàn bộ UI native callbacks cần điều phối qua dispatcher phù hợp, không làm blocking I/O trên UI thread. Hủy/cleanup hooks, hotkeys, mutex, timer, tray icons khi thoát.

## 4. Đặc tả core: hình học, DPI và Window Engine

### 4.1 Coordinate contract

- WPF presentation: DIP, 1 DIP tại 96 DPI tương ứng 1 physical pixel.
- Native placement: physical pixels trong virtual desktop, tọa độ signed; màn hình bên trái/trên có thể có X/Y âm.
- `RECT`: left/top inclusive, right/bottom exclusive theo quy ước Win32; width = right-left, height = bottom-top; validate kích thước dương, tránh overflow khi tính trung gian.
- `GetMonitorInfo` cung cấp rcMonitor và rcWork; mặc định bố cục nằm trong rcWork để không đè taskbar. Không giả định work area bắt đầu từ (0,0) hay taskbar luôn ở dưới.
- `GetWindowRect` có thể chứa viền resize vô hình, chịu DPI virtualization tùy caller; `DWMWA_EXTENDED_FRAME_BOUNDS` không được DPI-adjust theo cách đó. Thiết lập PerMonitorV2 trước HWND, xác minh hệ tọa độ tương thích trước khi trừ hai bounds.
- `WINDOWPLACEMENT` dùng workspace coordinates cho cửa sổ top-level không phải tool window; dùng nguyên snapshot qua Get/SetWindowPlacement, không truyền rectangle này cho SetWindowPos như screen coordinates.
- `GetDpiForWindow` phụ thuộc DPI awareness của window được hỏi. Gate A phải chọn cách lấy DPI **màn hình đích** bằng API được tài liệu hóa, ví dụ probe HWND PerMonitorV2 do SnapSpace sở hữu đặt trên monitor đích (nếu dùng phải quản lý vòng đời, không flash/activate, không đổi user windows), hoặc phương án documented khác được kiểm chứng. Không chỉ dùng DPI của ứng dụng bên thứ ba.

Gap conversion đề xuất: round-to-nearest, tie away from zero cho giá trị gap không âm, một lần tại monitor boundary. `gapPx = round(gapDip × dpi / 96)`. Với 14/12 DIP: 100% = 14/12 px; 125% = 18/15; 150% = 21/18; 175% = 25/21; 200% = 28/24. Sử dụng cùng policy trên preview, placement và tests. Không làm tròn lại mỗi rectangle độc lập khiến mất pixel ở cạnh chung.

### 4.2 Discovery & eligibility

`EnumWindows` liệt kê top-level windows; đọc title, PID, visibility, styles, owner, cloaked state, native bounds và monitor. Tách discoverable và eligible; mỗi window bị skip nên có reason nếu cần diagnostic. Lọc chính SnapSpace (kể cả overlay), desktop/shell, invisible, cloaked, invalid HWND, inappropriate tool/owned windows, minimized/fullscreen không hỗ trợ. Không loại toàn bộ cửa sổ owned hoặc không có title một cách mù quáng; xác định chính sách dựa trên test ứng dụng phổ biến. Không dựa vào process name đơn lẻ. Đánh giá resizability (WS_THICKFRAME/WS_SIZEBOX là tín hiệu, không đảm bảo app tuân thủ). Kiểm tra quyền truy cập và khả năng di chuyển; elevated/UIPI không được coi là luôn thành công hoặc luôn thất bại. Không tự elevate.

Dùng identity gồm HWND, PID, thread ID và process creation time khi truy cập được; kiểm tra lại ngay trước placement/Undo. Những thuộc tính này giảm nguy cơ reuse, nhưng không bảo đảm tuyệt đối nhận ra HWND được tái sử dụng trong cùng thread/process; nếu nhận dạng không đủ chắc, skip Undo; cân nhắc theo dõi lifetime bằng sự kiện destroy nếu thiết kế cần. Không lưu HWND qua restart. Giới hạn danh sách windows theo nhu cầu, không thu thập nội dung/private metadata không cần thiết.

### 4.3 Visible-frame compensation

Gọi N = native rectangle từ GetWindowRect, V = visible frame từ DWM, T = target visible rectangle. Công thức theo từng cạnh (ký hiệu là contract đề xuất, không phải tên class bắt buộc):

```
leftOffset   = V.left   - N.left
 topOffset   = V.top    - N.top
rightOffset  = N.right  - V.right
bottomOffset = N.bottom - V.bottom
nativeTarget = (T.left-leftOffset, T.top-topOffset,
                T.right+rightOffset, T.bottom+bottomOffset)
```

Không mặc định offset đối xứng, không tự clamp âm khi chưa có lý do. Ví dụ N=(92,100,908,708), V=(100,100,900,700), T=(14,14,1000,700) → nativeTarget=(6,14,1008,708). DWM bounds không gồm mọi shadow/antialias; tiêu chí đo theo rectangle DWM, không đo pixel shadow. DWM thất bại hoặc rectangle không hợp lệ: không tuyên bố gap chính xác; skip hoặc fallback được thiết kế rõ, đánh dấu degraded result.

### 4.4 Placement algorithm

1. Validate operation, rectangle và identity; kiểm tra state và eligibility lại.
2. Xác định monitor đích và rcWork; target visible rectangle do caller cung cấp. S02 nhận rectangle trực tiếp, không implement toàn bộ S03 layout.
3. Snapshot trước thay đổi; lấy N/V, kiểm tra cùng hệ tọa độ.
4. Tính nativeTarget. Dùng SetWindowPos với flags phù hợp (ví dụ NOACTIVATE, NOZORDER, cân nhắc NOOWNERZORDER) để không vô tình đổi focus/z-order. Không gửi message blocking vô hạn tới app khác; nghiên cứu hành vi SWP_ASYNCWINDOWPOS và cách kiểm tra hoàn thành trước khi chọn.
5. Verify native/visible bounds thực tế sau khi app ổn định, với timeout hữu hạn và cancellation. Không polling liên tục khi idle.
6. Khi chuyển DPI và border thay đổi, cho phép tối đa một lượt correction có điều kiện sau khi đọc lại geometry. Không cưỡng chế bằng loop. Nếu app áp min size hoặc tự đổi vị trí, ghi kết quả actual/deviation; không coi là exact success.
7. Nếu cửa sổ bị đóng, identity mismatch, topology thay đổi, access denied, timeout hoặc state không hỗ trợ: dừng thao tác liên quan, trả reason rõ ràng. Không đụng app khác ngoài selection.

State policy đề xuất S02: normal resizable windows trước; minimized/fullscreen skip; maximized chỉ hỗ trợ nếu có thiết kế restore/snapshot/Undo kiểm chứng, không tự bỏ qua state. Non-resizable chỉ move nếu có chế độ rõ ràng được owner duyệt; không bóp méo kích thước. Không force minimize/restore app khi chưa có thao tác người dùng cho phép.

### 4.5 Undo & operation results

Snapshot ghi raw WINDOWPLACEMENT (length đúng, fields đúng kiểu), identity, monitor/work area, visible/native bounds, window state và kết quả từng thao tác. Undo theo transaction (một lần Apply hoặc một lần drop), không phải từng pixel animation. Batch snapshot trước khi đổi; giữ danh sách cửa sổ thực sự đã thay đổi, kể cả API thành công một phần hoặc verify thất bại nhưng geometry đã đổi. Undo chỉ trên identity còn hợp lệ, skip nếu không an toàn. Nếu topology đổi, không restore mù vào màn hình đã mất; báo limitation hoặc remap theo policy được duyệt. Không restore cửa sổ đã đóng hoặc tự mở lại app. Không tự rollback toàn batch nếu chưa được thiết kế; owner phải thấy partial result và có Undo phần đã đổi. Undo có thể partial/fail; không hiển thị thành công giả.

Đề xuất history in-memory, ít nhất một transaction gần nhất; giới hạn số lượng nếu có stack (ví dụ 10, cần duyệt). Không persist HWND. Nếu operation mới hoàn toàn không đổi gì, không xóa transaction Undo trước đó. Ngăn concurrent operations xung đột (serialize/cancel theo policy rõ); không tạo snapshot mới từ intermediate animation frames.

Result contract đề xuất: success exact (sai lệch từng cạnh visible ≤1 physical px khi supported), partial/degraded, skipped, failed; reason codes như InvalidIdentity, UnsupportedState, AccessDenied, InvalidGeometry, DwmUnavailable, SizeConstraint, Timeout, MonitorChanged, Cancelled, NativeError. Ghi requested/actual rectangles, monitor/DPI nếu có, operation ID, native error chỉ khi API hỗ trợ và capture đúng lúc. UI dùng thông báo dễ hiểu, không hiển thị lỗi thô gây hoang mang.

## 5. Layout Engine — đặc tả S03 và preset

### 5.1 Geometry

Vùng khả dụng sau outer gap là `[rcWork.left+outerPx, rcWork.top+outerPx, rcWork.right-outerPx, rcWork.bottom-outerPx]`. Với N vùng theo chiều ngang, tổng chiều rộng có thể phân chia = availableWidth - (N-1)×innerPx. Phân bổ theo weights đã xác định; tính ranh giới từ tổng tích lũy và chia phần dư deterministic, vùng cuối nhận phần còn lại; không chia tổng width đã gồm gaps. Tương tự chiều dọc. Không có overlap, không thoát vùng work area, mọi gap bằng pixel đã quy đổi nếu kích thước hợp lệ. Reject layout nếu gap làm vùng không còn kích thước dương hoặc dưới minimum geometry policy; không tự đổi giá trị user mà không thông báo.

Ví dụ test chính xác: rcWork=(0,0,2560,1400), DPI 96, outer=14, inner=12, 67:33. Available width=2532, partition width=2520, width1=round(2520×0.67)=1688, width2=832; visible zone1=(14,14,1702,1386), zone2=(1714,14,2546,1386). Dùng 67/100 và 33/100 theo LayoutDefaults hiện tại, không thay bằng 2/3 và 1/3. Với rcWork dịch sang trái hoặc lên trên, kích thước không đổi và tọa độ dịch tương ứng. Preview scale từ geometry hoặc normalized zone model chung; không dùng phép tính riêng sai khác với placement.

### 5.2 Chín built-in layouts

| ID đề xuất | Bố cục | Quy tắc |
|---|---|---|
| split-50 | 50:50 | hai cột bằng nhau |
| split-67 | 67:33 | trái lớn, mặc định |
| split-33 | 33:67 | phải lớn |
| three-columns | Ba cột | ba cột bằng nhau |
| main-and-two | Một lớn, hai nhỏ | trái 67%; phải 33%, chia trên/dưới bằng nhau |
| grid-2x2 | Bốn cửa sổ | hai hàng, hai cột |
| top-bottom | Trên/Dưới | hai hàng bằng nhau |
| full-inset | Toàn vùng có viền | một zone toàn available area, không maximize native |
| centered | Căn giữa | một zone giữa, kích thước đề xuất 70% rộng, 90% cao của available area; owner xác nhận |

Số vùng stable, thứ tự đọc trái→phải, trên→dưới hoặc rõ theo layout; chọn một quy tắc và test. Không tạo cửa sổ mới để lấp zone rỗng; không tự động di chuyển cửa sổ ngoài selection. Mỗi window tối đa một zone trong một Apply; một zone tối đa một window mặc định. Ít cửa sổ hơn zone: giữ zone trống. Nhiều hơn: thông báo chọn subset. Không resize mọi ứng dụng chỉ vì chọn preset/đổi slider; phải có Apply hoặc drop chủ động.

### 5.3 Settings & custom layouts (đề xuất cần duyệt)

Outer 0–64 DIP, Inner 0–48 DIP, step 1 hoặc 2 DIP, nhập số tùy UX; không âm/NaN/infinity; reset 14/12. Cấu hình mặc định 67:33, lưu phiên bản schema. S07 editor cho phép thêm/sửa layout bằng chia hàng/cột và weights; tối giản hơn arbitrary polygons. Hỗ trợ 60:40, 75:25, rename, duplicate, delete preset, reset built-ins; built-ins không ghi đè trực tiếp (duplicate để chỉnh). Validate tên/id duy nhất, zone không overlap, weights >0, bounds normalized hợp lệ, giới hạn số zones hợp lý (đề xuất 1–8), xác nhận khi xóa preset đang dùng. Nếu monitor mất, fallback preset mặc định hoặc monitor hiện có có thông báo, không phụ thuộc vào device name duy nhất qua mọi lần restart. Không tự apply preset lúc startup.

## 6. UX và interaction

### 6.1 Main UI (S04)

Một cửa sổ quản lý nhỏ gọn: header SnapSpace, layout gallery 9 presets, preview tương ứng monitor aspect ratio, selector monitor, Outer/Inner gap, chọn window/zone nếu có chức năng ở phiên đó, Apply và Undo với enablement đúng, Settings/Tray behavior. Có thể tổ chức thành 2 view chính Layouts và Settings; không thêm dashboard không cần thiết. Preview phản hồi ngay khi đổi settings nhưng không di chuyển app trước Apply. Các chức năng chưa triển khai phải disabled/ghi rõ, không fake success.

Dark/Light/System (dark mặc định), accent #849BFF; native chrome và rounded corners nếu supported; không ép corner khi maximized/snapped. Font tiếng Việt rõ; resize không overlap/clipping, min dimensions hợp lý, scroll nếu cần; trạng thái hover/selected/pressed/focus/disabled rõ, contrast đủ, không chỉ dựa vào màu để phân biệt lỗi. Tab/Shift+Tab, Enter/Space, Esc, automation labels cho controls; focus restoration sau overlay/dialog. Hỗ trợ DPI 100–200%, native title bar/Windows Snap không hỏng. Animation không làm UI lag. Mica/Acrylic là tùy chọn đề xuất, không bắt buộc.

### 6.2 Quick interaction (S05)

Hotkeys đề xuất (phải kiểm tra conflict, owner có thể đổi):

| Shortcut | Action |
|---|---|
| Ctrl+Alt+Space | Quick Layout |
| Ctrl+Alt+Z | Undo |
| Ctrl+Alt+Left / Right | Đưa cửa sổ foreground vào vùng trái/phải phù hợp layout hiện hành, policy zone rõ |
| Shift + drag | Hiện overlay zone, drop vào zone |
| Esc | Hủy overlay/selection |

Không override Win+Arrow, Win+Z, Alt+F4 hoặc chức năng native. RegisterHotKey/UnregisterHotKey với ID ổn định và conflict handling, không đăng ký lại vô hạn; configurable, xử lý failure mà app vẫn chạy. Quick Layout: mở nhanh, chọn monitor/layout, chọn windows vào zones, Apply rõ ràng; nhớ selection khi hợp lý, không auto activate unrelated apps. Lấy foreground window trước khi popup chiếm focus nếu action yêu cầu.

Drag-to-zone: ưu tiên SetWinEventHook out-of-context cho MOVESIZESTART/END, giữ callback delegate lifetime, marshal qua dispatcher, lọc own windows; chỉ bật overlay khi thao tác move phù hợp và Shift được giữ, không bật khi resize thông thường. Overlay per-monitor, non-activating, không chặn thao tác input ngoài mục đích, hiển thị đúng zone ở DPI tương ứng. Hit-test pointer/drop, cancel khi Shift release/Esc (xác định timing cụ thể tại Gate A), window destroyed, monitor change hoặc move end không hợp lệ; không để overlay treo. Normal drag không Shift phải giữ Windows Snap. Cân nhắc edge contention và không hứa vô hiệu hóa native snap; kiểm chứng real desktop trước release. Không global low-level hook nếu documented event mechanism đủ; nếu cần phải có approval và lý do.

### 6.3 System integration (S06)

Tray icon (NotifyIcon hoặc native phù hợp WPF), menu Open, Quick Layout, Undo, Settings, Exit; disable unavailable actions. Close-to-tray mặc định đề xuất, first-close giải thích ngắn; explicit Exit đóng thật, giải phóng resources. Minimize không tạo instance mới. Startup enabled mặc định theo baseline, chỉ ghi HKCU Run khi có flow cài đặt/chấp thuận phù hợp, không thay đổi system settings ngoài quyền gate. Quote executable path, hỗ trợ spaces, xử lý path đổi/uninstall, startup silent tray nếu settings hợp lệ; tắt startup phải xóa entry do SnapSpace tạo, không đụng entry khác. Không tạo scheduled task/admin service. Single Instance giữ mutex hiện có; nếu muốn second launch activate instance đầu, thiết kế IPC local an toàn, optional nếu owner yêu cầu.

Settings tại `%LOCALAPPDATA%/SnapSpace/` (file name đề xuất settings.json; schemaVersion, defaults, theme, gaps, layoutId, monitor preferences, hotkeys, tray/startup/animation). Validate từng field, migrate known schema, không overwrite silently version mới hơn chưa hiểu. Ghi temp cùng thư mục, flush và atomic replace/rename theo API phù hợp; serialize concurrent saves, backup last known-good, handle read-only/disk-full/corrupt JSON. Không lưu secret hoặc machine paths vào repo. Load fallback defaults với thông báo phù hợp, không đăng ký startup/hotkeys lỗi từ file hỏng. Save debounce khi slider đổi, flush on exit; không infinite save loop.

Animation tùy chọn bật mặc định, target 120–180 ms, respect Windows reduce-motion/animation setting; đo instantaneous placement trước. Animation external windows có thể gây lag/focus changes; chỉ bật với supported windows và có cancellation, không unbounded SetWindowPos loop, không ghi snapshot mỗi frame. Nếu app phản hồi chậm hoặc unsupported, fallback instant được ghi nhận. Owner nghiệm thu thực tế; không hi sinh độ chính xác/ổn định để đạt animation.

## 7. Roadmap thực hiện — S02 đến S08

Mỗi session có Gate A/B/C và Graceful Stop. Gate A phải xác minh trạng thái thật, xác định rõ files, API, risks, test cases, acceptance, phần defer. Gate B chỉ thực hiện đã được duyệt. Gate C không tự coi owner acceptance là PASS chỉ vì build xanh. Nếu owner muốn giảm số lần trao đổi, có thể cấp trước phạm vi nhiều gate bằng văn bản, nhưng agent vẫn phải dừng khi gặp blocker, scope creep, quyết định mới quan trọng hoặc trước merge/release. Không tự coi tài liệu này là quyền bỏ qua gate.

### S01 — Project Foundation (Accepted)

Không làm lại. Verify startup, baseline, dependencies, mutex, native chrome, docs; chỉ sửa regression nếu phát hiện thực tế và được owner duyệt. Giữ nghiệm thu cũ; xác minh initial commit có tồn tại trên máy clone. Không thêm empty tests để tăng count.

### S02 — Core Window Engine

**Branch đề xuất:** `feature/s02-window-engine`.

- Gate A: review documented Win32/DWM contracts, design identity/eligibility, DPI, monitor, frame offsets, placement, snapshot, Undo, failure policy. Nêu rõ supported/unsupported window states, worked examples 100/125/150%, negative coordinates, mixed-DPI. Đề xuất native signatures, file structure và timeout/cancellation. Kiểm tra process architecture, PerMonitorV2 và quyền truy cập desktop. Không chạy thao tác lên windows user trong design gate.
- Gate B: tạo Core geometry/identity/result models tối thiểu; native interop, monitor discovery, Window Discovery & Eligibility, Frame Geometry, Placement, Snapshot/Undo. Tách pure geometry và native service để test. Dùng dedicated test windows hoặc harness cho integration. Không xây Layout Engine hoặc redesign UI. Không cần xuất hiện tất cả services trên shell; harness test riêng có thể nhận explicit target rectangle.
- Gate C: test discovery và skip reasons, native signatures, per-edge compensation, target rectangle placement, identity/state races, bounded correction, partial failure và Undo. Dedicated windows bình thường, 2 windows trong một batch. Đo actual DWM bounds; report requested/actual và deviation. Mixed-DPI nếu có hardware; không có thì PENDING với test instruction. Regression S01. Owner xác nhận kết quả trước merge.
- Done khi supported windows di chuyển/resize/Undo an toàn và chính xác theo contract, lỗi có outcome rõ, không còn P0/P1 trong supported scope, không làm hỏng shell. Các state nâng cao có thể defer nếu skip an toàn, ghi rõ limitation.

### S03 — Layout Engine

**Branch:** `feature/s03-layout-engine`.

- Gate A: định nghĩa zone model, built-ins, layout computation, rounding, gap validation, monitor geometry, binding window-to-zone và transaction boundary; quyết định center sizing, gap limits. Không chỉnh UI lớn.
- Gate B: triển khai pure layout engine và 9 built-ins; chuyển gap DIP→px một lần; preview geometry chung; validate input/zone model; nối output rectangles vào S02 placement/Undo bằng service/harness có explicit selection. Multi-monitor: chọn work area đích, không tự kéo app qua monitor khi chưa chọn. Không làm custom editor/full preset persistence, hooks, tray.
- Gate C: test 9 layouts, widths odd/even, gaps zero/max/invalid, rcWork âm, taskbar offsets, monitor aspect ratios, DPI 100/125/150/175/200; verify không overlap, không overflow, deterministic rounding, giữ 67:33 sau gaps. Apply với số window ít/đủ/nhiều hơn zones, partial failure/Undo; actual gap measured trên dedicated windows. Regression S01/S02.
- Done khi tất cả built-in layouts chạy đúng, invalid geometry bị reject, preview và engine dùng cùng contract. Không đánh dấu mọi layout đã test native nếu mới test pure math.

### S04 — User Interface

**Branch:** `feature/s04-user-interface`.

- Gate A: wireframe và flow Layout/Settings, layout gallery, monitor selector, preview, controls, window list/assignment, Apply/Undo, loading/empty/error states; define keyboard navigation và accessibility. Owner duyệt visual direction nếu có redesign đáng kể.
- Gate B: MVVM nhẹ, responsive WPF native chrome; Dark/Light/System, accent, 9 gallery previews; gap controls, window/zone selection, monitor selection, Apply/Undo nối services thật, feedback partial failures. Tùy chọn chưa có S05/S06/S07 phải ghi rõ disabled. Không fake backend. Không thêm cloud.
- Gate C: kiểm tra visual ở normal/minimized/maximized/restored, min-size và 2560×1440/màn hình nhỏ; native snapping, keyboard/Tab/Shift+Tab/Enter/Space/Esc, focus indicator, automation labels, tiếng Việt, theme switching, preview accuracy, selection validity, Apply/Undo. Lặp nhiều lần, không double execution; khi window đóng giữa selection và Apply phải báo lỗi phù hợp.
- Done khi owner thực sự có thể dùng UI để bố trí 2 hoặc nhiều cửa sổ theo built-ins, không phụ thuộc terminal/harness; không còn controls giả; không regression S01–S03.

### S05 — Quick Snap Interaction

**Branch:** `feature/s05-quick-snap`.

- Gate A: hotkey scheme, hook lifecycle, drag detection, monitor overlay rendering/activation/cancellation, conflict with Windows Snap, input/focus behavior; define timing and event sequencing, decide quick UI workflow. Kiểm tra documented API, không tự cài global keyboard hook khi chưa có lý do.
- Gate B: RegisterHotKey, configurable hotkeys với validation và collision recovery; Quick Layout popup, foreground selection, Shift-drag zone overlay, drop-to-zone, cancel, Undo shortcut; dùng S02/S03 services chung; no constant background polling. Test overlays do SnapSpace sở hữu.
- Gate C: hotkey success/conflict, old registration released, rapid repeated opens, focus preserved/restored, overlay DPI/monitor geometry, Shift drag valid/invalid, resize không kích hoạt overlay, cancel Esc/release/close, native Snap drag/Win+Arrow vẫn hoạt động, no stuck overlay, no unwanted positioning. Measure Quick Layout latency (cold/warm). Regression S01–S04.
- Done khi workflow nhanh, stable, không can thiệp native snapping ngoài thao tác SnapSpace chủ động. Nếu Shift-drag cạnh màn hình có conflict chưa giải quyết được, không tự công bố PASS; thiết kế fallback rõ và xin owner duyệt.

### S06 — System Integration

**Branch:** `feature/s06-system-integration`.

- Gate A: lifecycle và close/exit, tray, startup permission/entry, persistence schema/recovery, animation policy, Windows settings respect, resource measurements. Owner duyệt close-to-tray/startup behavior và quyền test registry cụ thể.
- Gate B: tray menu, application lifecycle, startup toggle per-user, atomic settings save/load/recovery; lưu theme/gap/layout/hotkey/preferences đã có; animation optional, bounded cancellable; release resources. Không cần service riêng. Không làm advanced IPC nếu không cần.
- Gate C: settings round-trip/reopen, missing/corrupt/unknown schema/read-only settings, atomic save, hotkey persistence/conflict, tray close/open/exit, Single Instance while tray, start/stop startup entry in authorized test, executable path with spaces, animation off/on/cancel, reduced motion, idle CPU/RAM. Không reboot máy người dùng nếu chưa cho phép; startup end-to-end sau login ghi PENDING nếu chưa thực hiện.
- Done khi app dùng hằng ngày không cần để shell mở, preferences được lưu an toàn, exit thật dọn tài nguyên, startup có thể tắt, không gây hỏng Windows. Regression S01–S05.

### S07 — Custom Layout & Presets

**Branch:** `feature/s07-custom-layouts`.

- Gate A: chọn editor đơn giản, normalized layout/split-tree model, validation, schema migration, preset naming/ordering, monitor preference fallback; quyết định maximum zones và layout import/export nếu owner yêu cầu. Không biến thành editor quá phức tạp.
- Gate B: create/edit/duplicate/rename/delete custom presets, resize weights hoặc chọn row/column split, live preview, validate overlap/bounds/gaps; preserve built-ins, integrate persistence, Quick Layout, monitor selection và Apply/Undo. Không tự mở app theo preset hoặc áp dụng lúc startup.
- Gate C: custom 60:40, 75:25, multi-row/column; invalid ratio, overlap, duplicate IDs, empty name, deletion selected preset, restart persistence, corrupt preset, schema migration, topology change, gap validation, built-ins unaffected; verify placement/Undo/Quick Layout với custom preset. Regression S01–S06.
- Done khi owner tạo, lưu, chọn và sử dụng bố cục riêng mà không chỉnh code; migration không mất settings hợp lệ. Phạm vi mở rộng theo owner, không tự thêm import format phức tạp.

### S08 — Final Acceptance & Release

**Branch:** `release/v1.0` hoặc `feature/s08-release`, owner quyết định.

- Gate A: audit scope, status of all acceptance IDs, known bugs, dependencies/security, performance baseline, packaging approach, release prerequisites. Chọn self-contained hoặc framework-dependent sau khi đo size/startup và xác định target user; không tuyên bố đã signed nếu không có signing certificate. Đề xuất portable ZIP/installer nếu phù hợp; không bắt buộc cài admin.
- Gate B: sửa regression có bằng chứng; release icon/metadata/version, user documentation (install/run/quit/startup/uninstall, hotkeys, settings, limitations), packaging, clean-machine checks; có thể bổ sung GitHub Actions CI Windows nếu owner duyệt, không sửa CODEOWNERS/protection. Không thêm feature ngoài scope để kịp release.
- Gate C: chạy full Debug/Release regression, native integration, end-to-end acceptance, performance tests, offline use, clean install/upgrade/uninstall/reinstall, verify artifacts/hash, no secrets, no temporary diagnostics. Owner chốt known limitations và release. Không publish GitHub Release/tag/installer ngoài approval.
- Done khi 9 built-in layouts, custom presets, Quick Layout, Shift-drag, gap settings, Undo, Tray, Startup, persistence, animations, Windows Snap compatibility và accessibility đã có evidence phù hợp; không có P0/P1 chưa giải quyết trong supported scope. Hardware-dependent PENDING phải được disclose và owner quyết định có chặn release không.

### S09 / S09.1 / S10 — Stabilization, High-Refresh-Rate Performance & Adaptive Display Profiles

- **S09 (`feature/s09-stabilization`):** Khắc phục các hạng mục P1/P2 từ kiểm toán độc lập (CustomLayoutEditor 1–8 vùng bảo toàn hình học, gỡ fallback QuickApply, tuần tự hóa DragMoveMonitor, bảo toàn Undo snapshot, thoát sạch khi tắt CloseToTray, kiểm tra an toàn installer/uninstaller, bổ sung `.github/workflows/windows-ci.yml`).
- **S09.1 (`fix/s09-1-performance`):** Sửa lỗi thanh cuộn chính do nested `ScrollViewer` ở `ListBox`, tối ưu chuyển tiếp Shift-drag, và nâng cấp `WindowPlacementService` / `HighResolutionAnimationPacer` sang hoạt ảnh theo `Stopwatch` + `CREATE_WAITABLE_TIMER_HIGH_RESOLUTION` thích ứng tần số quét (60–165+ Hz).
- **S10 (`feature/s10-adaptive-display-profiles`):** Tự động nhận diện cấu trúc màn hình (`DisplayTopologyDetector`: LaptopOnly, ExternalOnly, Extended, Duplicated, MultiMonitor), lưu trữ độc lập `DisplayProfile` theo từng cấu hình & từng màn hình (`AppSettings` v2 di chuyển không phá hủy dữ liệu v1, không lưu HWND), gộp sự kiện `WM_DISPLAYCHANGE`/`WM_DPICHANGED`/`WM_POWERBROADCAST`/`WM_DEVICECHANGE` qua `DisplayChangeCoordinator`, và chạy nhịp hoạt ảnh độc lập theo tần số quét từng màn hình. Chuyển hồ sơ không bao giờ tự ý di chuyển cửa sổ ứng dụng đang mở. (Lưu ý: S09.2 chưa được thực hiện trên `main`; Stable Release chờ nghiệm thu phần cứng thực tế.)

## 8. Test matrix — danh sách bắt buộc và cách chứng minh

Dùng ID để report từng case. PASS = có evidence đã chạy và expected result đúng; FAIL = đã chạy và sai; PENDING = chưa chạy/thiếu môi trường; N/A = ngoài phạm vi có lý do. Không đổi FAIL thành N/A tùy tiện. Các case dưới đây là minimum test plan, có thể nhóm thành parameterized tests; số lượng test không phải mục tiêu. Unit test không tác động desktop; integration chạy trên dedicated windows có timeout/cleanup. Không thử elevated/fullscreen/hung app trên công việc đang mở của người dùng.

| ID | Session | Kiểm tra | Expected result / evidence |
|---|---|---|---|
| F01 | S01+ | Restore, Debug/Release build/test | 0 build errors, test results có exit codes; warnings ghi rõ |
| F02 | S01+ | Startup, close, reopen | app mở/thoát sạch; không treo process |
| F03 | S01+ | Concurrent startup, abandoned mutex/reacquire | một primary instance, second exits, reopen thành công |
| F04 | S01+ | Native chrome/minimize/maximize/restore | button, double-click, Win+Up/Down, Alt+Space, 3 vòng; restore bounds đúng |
| F05 | S01+ | Responsive preview | min-size, 400×300, 680×500, 1000×700, max viewport DIP; không méo/chồng lấn; scroll hợp lý |
| W01 | S02 | Interop x64 structs/signatures | struct sizes/fields đúng documented APIs, HRESULT/Win32 errors xử lý đúng |
| W02 | S02 | Discovery visible normal windows | dedicated windows được liệt kê đúng; exclude SnapSpace/shell/hidden/cloaked/tool khi policy yêu cầu |
| W03 | S02 | State eligibility | minimized/fullscreen/nonresizable/maximized/elevated xử lý theo policy; reason không giả định |
| W04 | S02 | Invalid/closed HWND | skip/fail rõ, không crash |
| W05 | S02 | Identity mismatch/reuse simulation | không place/Undo vào window khác; nếu identity không chắc thì skip |
| W06 | S02 | Physical signed rectangles | width/height đúng, X/Y âm, reject zero/negative/overflow |
| W07 | S02 | Asymmetric frame offsets | per-edge math đúng, target→native→visible inverse; DWM unavailable degraded/skip |
| W08 | S02 | Monitor rcWork vs rcMonitor | taskbar offsets, monitor left/above; không place ra ngoài target work area |
| W09 | S02 | DPI conversion | 96/120/144/168/192 DPI; expected gaps ở §4.1 |
| W10 | S02 | Same-monitor placement | dedicated normal windows; requested/actual DWM edges, ≤1px nếu supported |
| W11 | S02 | Cross-monitor mixed DPI | verify target-monitor DPI và changed border, tối đa 1 correction; nếu không có thiết bị PENDING |
| W12 | S02 | Min-size / app adjusts position | partial/degraded hoặc skip, actual bounds + reason; no infinite retries |
| W13 | S02 | Focus/z-order | không activate/reorder ngoài policy; compare foreground/z-order trước sau |
| W14 | S02 | Timeout/slow app/native failures | operation bounded, UI responsive, native errors surfaced |
| W15 | S02 | Undo normal placement | raw snapshot restore đúng state/position; repeated Undo policy nhất quán |
| W16 | S02 | Partial batch | chỉ target windows bị tác động; outcome từng window; Undo cả phần thực sự thay đổi |
| W17 | S02 | Window closes/topology change during Apply/Undo | no crash/no unrelated placement; safe partial result |
| W18 | S02 | Concurrent operations | serialize/cancel, no conflicting snapshots/corruption |
| L01 | S03 | All 9 built-ins | expected zone counts, ordering, proportions và bounds |
| L02 | S03 | Known 2560×1400 sample | đúng rectangles ở §5.1 |
| L03 | S03 | Odd widths/heights, shared edges | no lost pixels/overlap; deterministic remainder |
| L04 | S03 | Zero/default/max gap, invalid input | supported values work; invalid geometry rejected, no silent changes |
| L05 | S03 | Negative origins/taskbar offsets/varied aspect ratios | translation invariant, contained in rcWork |
| L06 | S03 | 5 DPI scales and normalized preview | same rules for preview/placement, no double scale |
| L07 | S03 | Fewer/equal/more windows than zones | empty zones safe, explicit selection, no duplicates |
| L08 | S03 | Apply and Undo across built-ins | actual visible gaps measured, partial outcomes handled |
| U01 | S04 | UI theme/accent/Vietnamese font | dark default, light/system behavior, labels readable |
| U02 | S04 | Responsive layout and chrome | small/normal/max/restore, preview proportional, native snap |
| U03 | S04 | Keyboard/accessibility | Tab order, Shift+Tab, Enter/Space, Esc, visible focus, UIA labels |
| U04 | S04 | Monitor/layout/gap changes | preview updates, no external window movement until Apply |
| U05 | S04 | Window selection and stale windows | invalid selections blocked, refresh/error appropriate |
| U06 | S04 | Apply/Undo enabled states | meaningful command states, no duplicated apply, result visible |
| U07 | S04 | Empty/error/partial states | usable when no eligible windows or monitor/DWM error |
| Q01 | S05 | Register/unregister global hotkeys | valid keys trigger correct commands; clean release |
| Q02 | S05 | Hotkey collision and edit | friendly conflict notice, restore last valid registration or disable explicitly |
| Q03 | S05 | Quick Layout opening/closing | rapid opens, Esc, focus behavior; no overlay leak |
| Q04 | S05 | Shift-drag valid drop | correct monitor zone and actual visible frame, Undo works |
| Q05 | S05 | Shift release/Esc/invalid drop/window closure | cancel cleanly; no unexpected movement |
| Q06 | S05 | Normal drag/resize/native Snap | no SnapSpace overlay or interception outside authorized gesture |
| Q07 | S05 | Mixed-DPI overlay/topology | zone geometry matches target; overlay cleanup on change |
| Q08 | S05 | Hook lifecycle/repeated rapid events | no stuck callback/overlay/handle leak, no crash on exit |
| I01 | S06 | Settings round-trip | changes survive close/reopen, schema valid |
| I02 | S06 | Missing/corrupt/unknown settings | defaults/recovery appropriate; preserve recoverable original |
| I03 | S06 | Read-only/disk full/interrupted save | previous valid file remains, error reported, no crash |
| I04 | S06 | Tray close/open/exit | shell hides/reopens, explicit Exit terminates, icon removed |
| I05 | S06 | Single Instance with tray | second launch behavior documented, no duplicate tray/worker |
| I06 | S06 | Startup toggle | authorized HKCU entry correct/quoted, disable removes own entry only |
| I07 | S06 | Startup actual login | correct silent/visible behavior and settings; manual if environment required |
| I08 | S06 | Animation on/off/cancel/reduced motion | final bounds accurate, no snapshot pollution, fallback safe |
| I09 | S06 | Resource cleanup | mutex/hotkeys/hooks/timers/tray released, repeat operations no persistent growth |
| P01 | S07 | Custom 60:40, 75:25, multi-zone | correct preview/placement and Undo |
| P02 | S07 | Invalid ratio/overlap/name/id | validation clear, no invalid persistence |
| P03 | S07 | Create/edit/duplicate/rename/delete | built-ins preserved; selected preset deletion handled |
| P04 | S07 | Preset persistence/migration | restart and old schema load, no loss of valid presets |
| P05 | S07 | Monitor missing/change | safe fallback, no unintended Apply |
| R01 | S08 | Full regression on Release | all supported feature tests, report any skipped configs |
| R02 | S08 | Offline app | all core features work without network; restore is development-only |
| R03 | S08 | Performance | measure startup, quick popup, idle CPU/RAM, animation; environment and p95 |
| R04 | S08 | Clean machine/install | framework runtime requirement or self-contained verified; app launches |
| R05 | S08 | Upgrade/uninstall | preserve settings per policy, remove startup entry/shortcut if owned; no unrelated deletions |
| R06 | S08 | Artifact verification | version, architecture, size, SHA256, signing status, docs and license decision |
| R07 | S08 | Security/dependencies | NuGet audit when network available, no secrets, no unsafe privilege escalation |
| R08 | S08 | Owner end-to-end | actual daily use workflow; screenshots/timing/results; owner approval |

### 8.1 Các manual acceptance scenarios quan trọng

**Scenario A — nhu cầu chính:** mở hai cửa sổ app thường (owner tự chọn Edge/Editor/etc.), chọn monitor, 67:33, 14/12 DIP; assign trái/phải, Apply. Đo visible bounds, xác nhận taskbar không bị đè, wallpaper lộ ra, gap đồng đều. Đổi 50:50 và Apply; Undo về vị trí trước lần Apply gần nhất. Kiểm tra không có app khác bị dịch.

**Scenario B — multi-window:** dùng 3 hoặc 4 dedicated windows, chọn three-columns/main-and-two/grid, bỏ một zone trống; apply, đóng một window, Undo. Không restore nhầm handle. Kiểm tra partial outcome.

**Scenario C — interaction:** Quick Layout shortcut, chọn preset, Esc cancel; Shift kéo một cửa sổ vào zone, drop, Undo; kéo bình thường không Shift, Win+Left/Right, Win+Z vẫn là Windows Snap. Thử hotkey conflict với chương trình khác nếu có, không thay system bindings.

**Scenario D — settings/lifecycle:** đổi theme/gap/hotkey/custom preset, close to tray, mở lại, exit, reopen; dữ liệu đúng. Startup toggle on/off với owner cho phép; verify entry, test login nếu có thể. Tắt animation, kiểm tra instant placement. Single Instance khi tray.

**Scenario E — hardware:** 100/125/150/175/200% nếu có môi trường thích hợp; không tự đổi display settings. Hai màn hình khác DPI, một màn hình bên trái/trên; chọn monitor khác, verify work area và Undo. Nếu chỉ có một monitor, ghi rõ test pure math và mixed-DPI native chưa chạy, cung cấp checklist cho owner.

### 8.2 Benchmark targets (đề xuất, không phải kết quả đã đạt)

| Metric | Target | Measurement |
|---|---|---|
| Idle CPU | trung bình <0,5% | Release, tray idle ổn định, lấy mẫu ít nhất 60s; ghi CPU normalization và hardware |
| Idle RAM | hướng tới <100 MB | ghi private bytes và working set riêng; đo sau warm-up và repeated workflows |
| Startup | <2s | process start đến first responsive shell; cold/warm, nhiều lượt, median/p95 |
| Quick Layout | <150ms | hotkey input đến first visible/interactive frame; cold/warm, median/p95 |
| Geometry | mỗi visible edge lệch tối đa 1 physical px | so actual DWM rectangle với requested, only supported resizable windows |
| Animation | khoảng 120–180ms | frame pacing và final bounds, on/off/cancel; không ép nếu app slow |
| Stability | không crash/leak/stuck hook | repeated Apply/Undo/overlay/tray cycles; đo handle/memory trend |
| Offline | không cần network runtime | chạy Release khi network unavailable, không tắt security controls |

Không thay target bằng kết quả dự đoán. Nếu không đạt, phân tích nguyên nhân và severity; không tối ưu bằng cách bỏ chức năng cốt lõi. Ghi measurement methodology, sample count, Windows version, DPI, build config, device; sanitize personal details trước commit.

## 9. Handoff standard, severity, và owner acceptance

### 9.1 Mẫu báo cáo bắt buộc

Lưu `report/Sxx_GATE_A_<TOPIC>_HANDOFF.md`, tương tự Gate B/C; folder local ignored. Tạo tên bugfix riêng nếu cần `Sxx_1_...`. Gửi report cho owner. Nội dung:

```text
# SnapSpace — Sxx Gate [A/B/C]
Date / agent / model (actual, if known)
Workspace (local only), branch, base HEAD, current HEAD
Authorization and scope
Executive summary and gate status
Files read / created / modified / deleted
Design decisions and rationale; approved vs proposed
Actual implementation / behavior
Commands executed and exit codes
Build Debug / Release results
Test IDs: PASS / FAIL / PENDING / N/A + evidence
Manual acceptance steps and actual results
Security/privacy and system changes (if any)
Performance measurements, if applicable
Known limitations and P0/P1/P2 issues
Git diff summary, staged status, commit hashes, PR URL if created
Deferred work and exact next action
Graceful Stop — awaiting owner approval
```

Gate A report thêm native API contract, proposed files, risks, test matrix, decisions requiring approval; Gate B report thêm implementation details và regression; Gate C thêm actual user acceptance, release/merge readiness. HANDOFF.md tracked chỉ chứa tóm tắt portable, không có full local paths, credentials, log raw, thông tin cá nhân. Không tự đánh dấu owner-approved khi chưa nhận xác nhận.

### 9.2 Severity and stop conditions

- P0: data loss, unsafe placement vào unrelated windows, security compromise, crash/hang nghiêm trọng, system-wide side effect không được phép. Stop, báo owner, không merge.
- P1: core feature fails trong supported scope, wrong gaps/Undo, native Snap regression, stuck overlay, startup/single instance failure, build/test regression blocking. Sửa và nghiệm thu lại trước merge, hoặc owner chấp thuận thay đổi supported scope có lý do.
- P2: cosmetic/nonblocking, môi trường giới hạn audit/test, hardware-dependent verification chưa chạy. Ghi limitation/plan; không tự xóa khỏi report.
- PENDING không đồng nghĩa FAIL hay PASS; ghi cách xác minh. N/A có justification.

### 9.3 Definition of Done

Gate A: scope và thiết kế đầy đủ, actual environment checked, không có thay đổi production; report và approval pending.
Gate B: production changes trong scope, tests có ý nghĩa, build/test đã chạy hoặc blocker nêu rõ, no unintended system changes, reviewable diff, report.
Gate C: manual/automated matrix theo scope, all supported critical cases PASS, owner nghiệm thu explicit, PR được review, owner merge. Không có P0/P1 chưa xử lý; P2/PENDING được owner chấp nhận rõ ràng. Release chỉ sau S08 và phê duyệt riêng.

Không tự bắt đầu phiên sau, tự cấp quyền, tự chạy command phá dữ liệu, tự publish, hoặc thực hiện hành động ngoài repo. Nếu bị chặn, làm phần có thể làm và báo exact blocker. Không lặp lại quá trình review vô hạn; một bugfix phải có reproduction/evidence hoặc ghi rõ chưa tái hiện.

## 10. Model selection và hướng dẫn phối hợp

Không phụ thuộc model vendor. Developer có Gemini Neon và Carbon theo thông tin owner cung cấp; tên model, reasoning levels và quota thực tế phải kiểm tra trong UI, không giả định danh sách model cố định hay khả năng vượt trội chưa benchmark. Khuyến nghị phân bổ theo độ khó:

| Session/task | Model đề xuất | Effort nếu có |
|---|---|---|
| S02 Gate A/B — Win32/DWM/DPI/Undo | Neon | High / mức cao nhất hợp lý cho B |
| S03 — pure layout math | Neon hoặc Carbon | High |
| S04 — WPF/UI | Carbon | High |
| S05 — native hooks/drag interaction | Neon | High / mức cao nhất hợp lý |
| S06 — lifecycle/settings/startup | Neon hoặc Carbon | High |
| S07 — preset editor | Carbon | High |
| S08 — review/release | Neon | High / mức cao nhất hợp lý |
| Documentation, Git, small bugfix | Carbon | Medium nếu có |

Nếu hết quota, lưu handoff và checkpoint trên branch theo quyền đã cấp; chuyển model khác chỉ sau khi đọc context. Một agent chính cho mỗi phiên. Không cần agent song song; nếu tách review agent, read-only và không cùng sửa một file/branch.

## 11. Documentation/reference checklist

Các trang dưới đây là điểm bắt đầu tra cứu kỹ thuật chính thức, không phải tuyên bố đã kiểm tra phiên bản mới nhất trong lúc tạo tài liệu. Agent Gate A phải xác minh documented API contracts hiện hành và ghi link cụ thể trong report:

- Windows API: https://learn.microsoft.com/windows/win32/api/
- GetWindowRect: https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-getwindowrect
- DwmGetWindowAttribute: https://learn.microsoft.com/windows/win32/api/dwmapi/nf-dwmapi-dwmgetwindowattribute
- DWMWINDOWATTRIBUTE: https://learn.microsoft.com/windows/win32/api/dwmapi/ne-dwmapi-dwmwindowattribute
- SetWindowPos: https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setwindowpos
- WINDOWPLACEMENT: https://learn.microsoft.com/windows/win32/api/winuser/ns-winuser-windowplacement
- GetDpiForWindow: https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-getdpiforwindow
- GetMonitorInfoW: https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-getmonitorinfow
- RegisterHotKey: https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-registerhotkey
- SetWinEventHook: https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setwineventhook
- WPF: https://learn.microsoft.com/dotnet/desktop/wpf/
- xUnit Microsoft.Testing.Platform: https://xunit.net/docs/getting-started/v3/microsoft-testing-platform
- GitHub protected branches: https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-protected-branches

## 12. Checklist bàn giao ngay cho developer

- [ ] Clone repo và xác minh đúng origin/main, HEAD và working tree.
- [ ] Đọc handbook + project docs, kiểm tra status mới nhất.
- [ ] Xác minh môi trường SDK/runtime, restore/build/test nếu được phép.
- [ ] Xác minh branch protection/CODEOWNERS tồn tại trên main bằng quyền phù hợp (không sửa rules).
- [ ] Chuẩn bị nhánh S02 theo quy trình, không push main.
- [ ] Làm S02 Gate A theo §7 và §4, gửi report cho owner.
- [ ] Chờ owner duyệt rồi triển khai S02 Gate B.
- [ ] Verify Gate C, gửi PR và hướng dẫn owner test.
- [ ] Lặp lại S03–S08, không vượt gate, không tự merge.

**Next authorized task by default:** S02 Gate A — Core Window Engine technical design, sau khi xác minh S01 accepted và Git foundation có commit. Nếu repository đã tiến xa hơn, không làm lại: báo owner, sử dụng handoff mới nhất và tiếp tục gate chưa hoàn tất sau phê duyệt. Nếu S01 commit chưa tồn tại hoặc code không khớp baseline, stop và báo owner trước khi triển khai.

**End of handbook.**
