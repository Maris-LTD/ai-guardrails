# Maris AI Guardrails

Bộ công cụ UPM (`com.maris.ai-guardrails`, v0.1.0, Unity 2022.3+) kiểm soát chất lượng code do AI sinh ra, gồm hai tầng và không thêm code vào Runtime của dự án host.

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

## Bộ rule và skill cho AI
Thư mục `AI~/` (Unity bỏ qua, không có `.meta`) chứa tài liệu để trỏ AI agent tới:
- `AI~/rules/coding-standards.md`: quy tắc code (đặt tên, vòng đời, cấp phát, tách UI).
- `AI~/skills/pr-review.md`: quy trình AI tự review diff của PR.

Đường dẫn thực tế: `Library/PackageCache/com.maris.ai-guardrails@<hash>/AI~/...` (Git URL) hoặc thư mục gốc package (từ ổ cứng). Nên chép hoặc tham chiếu chúng từ `CLAUDE.md`/`AGENTS.md` của dự án.

## Lưu ý
- Hook không áp dụng nếu dự án đặt `core.hooksPath` khác; khi đó hãy chép tay `AI~/hooks/pre-commit` vào thư mục hook đó.
- Hook hoạt động khi `.git` nằm ở thư mục dự án hoặc thư mục cha (cả worktree/submodule).
- Sau lần đầu mở package từ ổ cứng, Unity sinh file `.meta` cho package; hãy commit chúng để cài qua Git URL hoạt động đúng.
