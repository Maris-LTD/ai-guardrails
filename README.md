# Maris AI Guardrails

Bộ công cụ UPM (`com.maris.ai-guardrails`, v0.2.0, Unity 2022.3+) kiểm soát chất lượng code do AI sinh ra, gồm hai tầng và không thêm code vào Runtime của dự án host.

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

## Tầng 1: các rule của pre-commit
| Rule | Chặn khi | Bỏ qua có chủ đích |
|---|---|---|
| 1. `.cs` / `.meta` | `.cs` mới trong `Assets/` thiếu `.cs.meta`; `.cs` bị xóa mà `.cs.meta` còn trong index | không |
| 2. Quy mô diff | Tổng dòng thêm+xóa của `*.cs` vượt `MAX_DIFF_LINES` (mặc định 400) | `ALLOW_LARGE_DIFF=1` |
| 3a. Trộn code và scene/prefab | Commit có **cả** `.cs` **lẫn** `.unity`/`.prefab`. Commit chỉ có scene/prefab (và `.meta`) vẫn được phép | `ALLOW_MIXED_DIFF=1` |
| 3b. `ProjectSettings/` | Có bất kỳ file nào trong `ProjectSettings/` trong commit | `ALLOW_SETTINGS_DIFF=1` |
| 4. Anti-pattern C# | Dòng thêm mới chứa `Camera.main`, `FindObjectOfType(s)`, `GameObject.Find`, `FindGameObjectWithTag`, `.tag ==`, `SendMessage`/`BroadcastMessage` (cảnh báo với `Debug.Log*`) | `ALLOW_ANTIPATTERNS=1`, hoặc ghi `guardrails-ignore` trong comment cuối dòng |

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

## Tự động đồng bộ rule/skill cho AI (`AISync`)
Khi Unity nạp script, `AISync` so hash nội dung `AI~/` với `Library/MarisAIGuardrails.sync.hash` và chỉ chép lại khi package đổi nội dung (hoặc file đích bị mất):
- `AI~/rules/coding-standards.md` -> `<dự án>/.claude/rules/maris-coding-standards.md`
- `AI~/skills/pr-review.md` -> `<dự án>/.claude/skills/pr-review/SKILL.md` (slash command `/pr-review`)

Hai đường dẫn này được thêm vào `.git/info/exclude` nên không hiện thành untracked file của team. Menu: `Tools > Maris AI Guardrails > Sync AI Rules & Skills` (ép đồng bộ), `Clean Synced AI Files` (gỡ file đã chép và dòng exclude, đồng thời tạo cờ `Library/MarisAIGuardrails.sync.disabled` để không tự sync lại; bấm `Sync AI Rules & Skills` để bật lại).

## Bộ rule và skill cho AI
Thư mục `AI~/` (Unity bỏ qua, không có `.meta`) chứa:
- `AI~/rules/coding-standards.md`: quy tắc code (đặt tên, vòng đời, cấp phát, tách UI).
- `AI~/skills/pr-review.md`: quy trình AI tự review diff của PR.
- `AI~/scripts/pr-check.sh`: thu thập context cho review PR.
- `AI~/hooks/pre-commit`: hook Tầng 1.

## Lưu ý
- Hook không áp dụng nếu dự án đặt `core.hooksPath` khác; khi đó hãy chép tay `AI~/hooks/pre-commit` vào thư mục hook đó.
- Hook hoạt động khi `.git` nằm ở thư mục dự án hoặc thư mục cha (cả worktree/submodule).
- Sau lần đầu mở package từ ổ cứng, Unity sinh file `.meta` cho package; hãy commit chúng để cài qua Git URL hoạt động đúng.
