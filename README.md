# Maris AI Guardrails

Bộ công cụ UPM (`com.maris.ai-guardrails`, v0.4.1, Unity 2022.3+) kiểm soát chất lượng code do AI sinh ra, gồm Roslyn Analyzer cộng hai tầng kiểm tra và không thêm code vào Runtime của dự án host.

| Tầng | Khi nào | Chạy bằng | Mục đích |
|---|---|---|---|
| 1 - Pre-commit | Mỗi `git commit` | Thuần shell, không mở Unity, vài giây | Chặn lỗi `.meta`, diff quá lớn, sửa nhầm Scene/Prefab/ProjectSettings, anti-pattern C# |
| 2 - Pre-merge / PR | Trước khi merge | Unity Editor hoặc `-batchmode` + AI review | Quét `Missing Script`/`Missing Reference`, AI review diff theo skill |

## Cài đặt
1. `Window > Package Manager > + > Add package from disk...` và chọn `package.json`, hoặc thêm qua Git URL.
2. `Tools > Maris AI Guardrails > Install Git Hooks` để chép hook vào `.git/hooks/pre-commit` của dự án.
   Hook cũ (không phải của package) được sao lưu thành `pre-commit.maris-backup`.
   `Uninstall Git Hooks` gỡ hook và khôi phục bản sao lưu.

Cần Git và `sh` (Git Bash trên Windows). Hook chỉ dùng `git`, `grep`, `sed`, `awk`, `sort`.

## Roslyn Analyzer (`MARIS001`-`MARIS009`)
`Analyzers/Maris.AIGuardrails.Analyzers.dll` kiểm tra tĩnh khi biên dịch, mọi rule ở mức `Warning` (hiện trong Unity Console và IDE, không làm hỏng build). Tắt cục bộ bằng `#pragma warning disable MARISxxx`.

| Mã | Cảnh báo khi |
|---|---|
| `MARIS001` | File `.cs` vượt 500 dòng (không tính dòng trống và khối `using`; bỏ qua `*.g.cs`) |
| `MARIS002` | Field `public` trong class kế thừa `MonoBehaviour` (bỏ qua `const`, `static readonly`; POCO, `struct`, `ScriptableObject` không bị) |
| `MARIS003` | LINQ, nối chuỗi `+`, `GetComponent*`, `FindObjectOfType*`, `Camera.main` trong `Update`/`FixedUpdate`/`LateUpdate` |
| `MARIS004` | `Animator.Set*`/`Play`/`CrossFade` hoặc `Material.Set*` nhận chuỗi thô trong `Update`/`FixedUpdate`/`LateUpdate` (dùng `Animator.StringToHash`/`Shader.PropertyToID`) |
| `MARIS005` | So sánh `.tag ==`/`!=` trên `GameObject`/`Component` (dùng `CompareTag`) |
| `MARIS006` | Phương thức `async void` |
| `MARIS007` | `new WaitForSeconds`/`WaitForSecondsRealtime`/`WaitForEndOfFrame`/`WaitForFixedUpdate` trong thân vòng lặp |
| `MARIS008` | `Awake`/`Start`/`Update`/`FixedUpdate`/`LateUpdate`/`OnEnable`/`OnDisable`/`OnDestroy` có thân hàm trống (bỏ qua hàm `virtual`) |
| `MARIS009` | Gọi `Debug.Log`/`LogWarning`/`LogError` |

### Phạm vi quét
Analyzer chỉ quét script nằm trong `Assets/Scripts/`, `Assets/_Game/Scripts/` và `Assets/Modules/` (gồm mọi thư mục con). Mọi file khác (package, `Plugins`, `Editor`, thư mục bên thứ ba...) bị bỏ qua. Danh sách cố định ở `AnalyzersSrc~/Maris.AIGuardrails.Analyzers/SourceFilter.cs`; sửa rồi build lại DLL nếu dự án dùng thư mục khác.

### Kích hoạt trong Unity (một lần sau khi import đầu tiên)
1. Trong Project window chọn `Packages/Maris AI Guardrails/Analyzers/Maris.AIGuardrails.Analyzers.dll`.
2. Trong Inspector, mở menu Asset Labels ở góc dưới và gắn nhãn `RoslynAnalyzer`.
3. Nếu cần, bỏ chọn các platform trong phần `Select platforms for plugin` (analyzer không cần chạy trong build).
4. Commit file `Maris.AIGuardrails.Analyzers.dll.meta` vào repo package để mọi người nhận được nhãn.

### Phát triển analyzer
Mã nguồn và unit test nằm ở `AnalyzersSrc~/` (Unity bỏ qua). Biên dịch và chép DLL:
```sh
cd AnalyzersSrc~
dotnet test Maris.AIGuardrails.Analyzers.Tests
dotnet build Maris.AIGuardrails.Analyzers -c Release
cp Maris.AIGuardrails.Analyzers/bin/Release/netstandard2.0/Maris.AIGuardrails.Analyzers.dll ../Analyzers/
```
Analyzer nhắm `netstandard2.0` với `Microsoft.CodeAnalysis.CSharp` 4.1.0 (tương thích Unity 2022.3).

## Tầng 1: các rule của pre-commit
| Rule | Chặn khi | Bỏ qua có chủ đích |
|---|---|---|
| 1. `.cs` / `.meta` | `.cs` mới trong `Assets/` thiếu `.cs.meta`; `.cs` bị xóa mà `.cs.meta` còn trong index | không |
| 2. Quy mô diff | Tổng dòng thêm+xóa của `*.cs` vượt `MAX_DIFF_LINES` (mặc định 400) | `ALLOW_LARGE_DIFF=1` |
| 3a. Trộn code và scene/prefab | Commit có **cả** `.cs` **lẫn** `.unity`/`.prefab`. Commit chỉ có scene/prefab (và `.meta`) vẫn được phép | `ALLOW_MIXED_DIFF=1` |
| 3b. `ProjectSettings/` | Có bất kỳ file nào trong `ProjectSettings/` trong commit | `ALLOW_SETTINGS_DIFF=1` |
| 4. Comment mới | Dòng thêm mới (`+`) trong `.cs` chứa `//` hoặc `/*`; comment có sẵn của file cũ không bị tính. Chặn commit | `ALLOW_NEW_COMMENTS=1`, hoặc ghi `guardrails-ignore` trên dòng đó |

Ví dụ: `ALLOW_SETTINGS_DIFF=1 git commit -m "..."`. Khẩn cấp (người dùng): `git commit --no-verify`.
Thông báo lỗi nêu rõ file, lý do và cách sửa để AI agent tự đọc log và xử lý.

## Tầng 2: kiểm tra tham chiếu asset
- Trong Editor: `Tools > Maris AI Guardrails > Validate Asset References`.
- CI / batchmode:
  ```sh
  Unity -batchmode -quit -projectPath <đường dẫn> \
    -executeMethod Maris.AIGuardrails.Editor.Validators.AssetReferenceValidator.ValidateFromCommandLine
  ```
  Exit code `0` = đạt, `1` = có lỗi hoặc validator gặp exception.
- Quét mọi Prefab và Scene trong `Assets/`: `Missing Script`, prefab asset bị mất, và property `ObjectReference` bị gãy (`objectReferenceValue == null` nhưng `objectReferenceInstanceIDValue != 0`).

## Quy trình review PR trước khi merge
1. Chuẩn bị context (chọn một):
   - Editor đang mở: `Tools > Maris AI Guardrails > Prepare PR Review` (chạy validator, ghi `Temp/maris-validator-report.txt` rồi gọi `pr-check.sh --skip-unity` để dùng chung logic phân tích; diff `.prefab`/`.unity`/`.asset`/`.meta` chỉ được liệt kê, không kèm nội dung).
   - Terminal, tại thư mục gốc dự án: `sh <package>/AI~/scripts/pr-check.sh [--skip-unity] [nhánh-gốc]` (`--skip-unity` đọc kết quả từ `Temp/maris-validator-report.txt`; log batchmode ở `Temp/maris-validator.log`). Script cảnh báo `[SerializeField]` bị đổi tên/xóa mà prefab/scene không đổi theo, thay đổi `.asmdef`, dependency mới; nếu Editor đang đóng và có `UNITY_EDITOR_PATH` (hoặc Unity Hub mặc định) thì tự chạy validator ở `-batchmode -nographics -quit`; nếu Editor đang mở thì chỉ hướng dẫn chạy trong Editor, không treo tiến trình.
2. Cả hai cách ghi kết quả vào `Temp/maris-pr-review-context.md`.
3. Mở Claude Code trong dự án và chạy `/pr-review`.
4. `/pr-review` ghi `Temp/maris-pr-review-report.json` và in tóm tắt ra chat. Mở `Tools > Maris AI Guardrails > Review Dashboard` để xem trực quan; cửa sổ tự làm mới khi file đổi, nút `Prepare Context` gọi lại bước 1.

### 5 trụ cột review
| Trụ cột | Khóa JSON | Nội dung |
|---|---|---|
| Guided Walkthrough | `walkthrough` | Thứ tự đọc file (Data -> Core -> UI), `before`/`after` của hành vi, sơ đồ Mermaid nếu luồng đổi |
| Risk Triage | `riskTriage` | Vùng `Red`/`Yellow`/`Green` kèm file, dòng, lý do. Đỏ: đổi state, đăng ký/hủy sự kiện, thứ tự async/Tween, công thức gameplay, sửa `.asmdef`, mọi giá trị `AIInvented` |
| Numbers & Logic Provenance | `provenance` | Mọi hằng số/công thức/ngưỡng/luật mới và nguồn: `Codebase`, `AssetConfig`, `SpecPrompt`, `AIInvented` |
| Implicit Assumption Audit | `assumptions` | Giả định ngầm và kịch bản làm nó gãy |
| Blast Radius | `blastRadius` | Script đổi -> `.prefab`/`.unity` đang gắn script đó |

Blast Radius lấy GUID từ `.cs.meta` rồi tìm `guid: <GUID>` trong text YAML của mọi `.prefab`/`.unity` dưới `Assets/` (không dùng `AssetDatabase`). Menu Unity dùng `BlastRadiusScanner` (C#); `pr-check.sh` chạy từ terminal dùng `grep` cho cùng kết quả. Cần `Asset Serialization = Force Text`; file nhị phân bị bỏ qua và được ghi chú. Chỉ tính script gắn trực tiếp, không lần theo Prefab Variant hay `.asset`.

### Review Dashboard
| Tab | Nội dung |
|---|---|
| Overview & Flow | Tóm tắt, Behavioral Delta, sơ đồ Mermaid vẽ offline (`Diagram`/`Raw Text`, `Copy Mermaid`, `Render Local mmdc`), thứ tự đọc file (`.unity`/`.prefab` được ping thay vì mở) |
| Risk Zones | Lọc Đỏ/Vàng/Xanh; bấm mục để mở IDE tại đúng dòng |
| Numbers & Logic Provenance | Bảng nguồn gốc, tô đỏ `AIInvented`, bộ lọc chỉ `AIInvented`, bấm để nhảy tới dòng |
| Assumptions & Blast Radius | Giả định dễ gãy; bấm đường dẫn Prefab/Scene để ping, nút `Open` để mở asset; script không bị prefab/scene nào gắn được gom vào một foldout |

#### Sơ đồ Mermaid offline
Sơ đồ được parse và vẽ ngay trong Editor bằng `GUI`/`Handles`, không gọi API ngoài hay mở URL nên mã nguồn nội bộ không rời máy. Hỗ trợ:
- `sequenceDiagram`: `participant Alias as TênClass`, mũi tên `->>` `-->>` `->` `-->`, `alt`/`opt`/`loop`/`else`/`end`, `Note over`. Participant trùng tên file `.cs` trong dự án thì bấm để mở file.
- `flowchart TD`/`LR`: node `A[Nhãn]`/`A{Nhãn}`/`A(Nhãn)`, cạnh `-->`, `-->|nhãn|`, `-.->`.
Cú pháp khác hiện thông báo và xem được ở `Raw Text`. Nút `Render Local mmdc` chỉ hiện khi `mmdc` (mermaid-cli cài cục bộ) có trong `PATH`; nó chạy tiến trình cục bộ và ghi `Temp/maris-diagram.png`.

#### Chấm điểm hành động và `Copy Fix Prompt`
Mỗi thẻ ở tab Risk Zones, Numbers & Logic Provenance và Assumptions có thanh `Chưa duyệt | Giữ | Sửa | Đưa ra Inspector` và ô ghi chú một dòng; thẻ `Giữ` được làm mờ. Trạng thái lưu ở `Temp/maris-pr-review-triage.json` (gắn với timestamp của report hiện tại) nên không mất khi domain reload/recompile; report mới thì bắt đầu lại. Nút `Copy Fix Prompt (N)` trên thanh công cụ gom các mục `Sửa` và `Đưa ra Inspector` thành prompt Markdown theo từng file (`file:line`, loại vấn đề, hành động `Sửa logic` hoặc `Tách thành [SerializeField]`, ghi chú) kèm nhắc quy chuẩn (không comment, không `Debug.Log`, gọn trong phạm vi, kiểm tra `MARIS001`-`MARIS009`), chép vào clipboard và báo xác nhận ở thanh trạng thái cuối cửa sổ. Mục `Đưa ra Inspector` kèm giá trị hiện tại làm default và danh sách prefab/scene bị ảnh hưởng; mục `Sửa` không có ghi chú thì AI được dặn hỏi lại thay vì tự đoán; mỗi mục có `symbol` (`Class.Method`) để định vị khi số dòng lệch. Dán prompt vào Claude Code để sửa.

#### Chạy review và kiểm tra lại trong dashboard
Cần lệnh `claude` (Claude Code CLI) trong `PATH`; dashboard không tự gọi mạng, nó chỉ mở CLI cục bộ (lần đầu có hộp xác nhận) và không bao giờ sửa code. `Run PR Review` chạy `Prepare Context` rồi `claude -p` chỉ với quyền đọc, `git diff/log/show/status/grep` và ghi đúng `Temp/maris-pr-review-report.json`. Việc sửa do bạn tự làm: `Copy Fix Prompt` rồi dán vào agent. Sau khi sửa, `Verify Fixes (N)` chỉ kiểm tra lại các mục đã chọn `Sửa`/`Đưa ra Inspector` (chỉ đọc), ghi `Temp/maris-pr-review-verify.json`; mỗi thẻ hiện `Fixed`/`Partial`/`NotFixed` kèm bằng chứng, lỗi mới do việc sửa gây ra (nếu có) hiện ở panel. Có nút `Hủy` và xem log (`Temp/maris-claude-<review|verify>.log`). Khi có report mới, các mục `Giữ` (kèm ghi chú) được giữ lại, các quyết định khác được reset. Dòng `Còn mở: N` (chưa duyệt + chờ sửa, không tính mục `Giữ` và mục đã verify `Fixed`) và số trên nhãn tab cho biết còn bao nhiêu issue chưa xử lý; công tắc `Ẩn mục đã Giữ` ẩn hoặc hiện lại các mục đã duyệt.

## Tự động đồng bộ rule/skill cho AI (`AISync`)
Khi Unity nạp script, `AISync` so hash nội dung `AI~/` với `Library/MarisAIGuardrails.sync.hash` và chỉ chép lại khi package đổi nội dung (hoặc file đích bị mất):
- `AI~/rules/coding-standards.md` -> `<dự án>/.claude/rules/maris-coding-standards.md`
- `AI~/skills/pr-review.md` -> `<dự án>/.claude/skills/pr-review/SKILL.md` (slash command `/pr-review`)

Hai đường dẫn này được thêm vào `.git/info/exclude` nên không hiện thành untracked file của team. Menu: `Tools > Maris AI Guardrails > Sync AI Rules & Skills` (ép đồng bộ), `Clean Synced AI Files` (gỡ file đã chép và dòng exclude, đồng thời tạo cờ `Library/MarisAIGuardrails.sync.disabled` để không tự sync lại; bấm `Sync AI Rules & Skills` để bật lại).

## Bộ rule và skill cho AI
Thư mục `AI~/` (Unity bỏ qua, không có `.meta`) chứa:
- `AI~/rules/coding-standards.md`: quy tắc code (đặt tên, vòng đời, `NonAlloc`, cấp phát, tách UI, file tối đa 500 dòng).
- `AI~/skills/pr-review.md`: quy trình AI tự review diff của PR (5 trụ cột, ghi `Temp/maris-pr-review-report.json`).
- `AI~/scripts/pr-check.sh`: thu thập context cho review PR.
- `AI~/hooks/pre-commit`: hook Tầng 1.

## Lưu ý
- Hook không áp dụng nếu dự án đặt `core.hooksPath` khác; khi đó hãy chép tay `AI~/hooks/pre-commit` vào thư mục hook đó.
- Hook hoạt động khi `.git` nằm ở thư mục dự án hoặc thư mục cha (cả worktree/submodule).
- Sau lần đầu mở package từ ổ cứng, Unity sinh file `.meta` cho package; hãy commit chúng để cài qua Git URL hoạt động đúng.
