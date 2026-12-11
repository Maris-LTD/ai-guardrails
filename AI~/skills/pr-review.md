---
name: pr-review
description: Review the diff of the current branch against its base before merging a Unity PR. Checks asset integrity, blast radius, risk triage, number/logic provenance, implicit assumptions, renamed [SerializeField] fields, event/async leaks, asmdef boundaries and performance anti-patterns, and writes Temp/maris-pr-review-report.json for the Review Dashboard, then ends with APPROVE or REQUEST CHANGES. Use for /pr-review or when asked to review a PR.
---

# Skill: PR Review (AI tự review diff trước khi merge)

Mục tiêu: tìm lỗi gây hỏng dữ liệu Unity, rò rỉ và vi phạm kiến trúc trong diff của một PR. Chỉ báo lỗi có bằng chứng trong diff; không sửa code khi đang review.

## Bước 0 - Đọc context có sẵn
`Temp/` nằm trong `.gitignore` nên `git`/`grep` không thấy file. Đọc trực tiếp bằng đường dẫn cụ thể `<thư mục gốc dự án>/Temp/maris-pr-review-context.md` (công cụ đọc file, không dùng `git grep`). File do `pr-check.sh` hoặc menu `Prepare PR Review` tạo, gồm cảnh báo rủi ro, kết quả validator, mục `## Blast Radius (Affected Prefabs & Scenes)` (script đổi -> prefab/scene gắn script đó), danh sách file đổi và diff của file code/cấu hình (`.prefab`/`.unity`/`.asset`/`.meta` chỉ được liệt kê, không kèm diff). Mục validator chia hai nhóm:
- `Issues trong file thuộc PR`: luôn là lỗi của PR.
- `Issues có sẵn (ngoài PR)` (`Pre-existing issues outside PR`): mặc định không tính cho PR. Ngoại lệ: nếu lỗi liên quan tới class hoặc `[SerializeField]` vừa bị đổi tên/xóa trong diff `.cs` của PR (đối chiếu tên field/class trong thông báo lỗi với dòng `-` của diff) thì vẫn tính là lỗi do PR gây ra, mức Blocker.
Cảnh báo `mixed PR` nghĩa là PR trộn `.cs` với scene/prefab: kiểm tra thay đổi scene/prefab có chủ đích và có lý do trong mô tả PR. Diff dài quá giới hạn sẽ bị cắt, file ghi rõ và cách đọc phần còn lại.
Cảnh báo `uncommitted changes not covered by this review` liệt kê file chưa commit; diff của review không bao gồm chúng nhưng validator quét working tree. Nếu một lỗi validator thuộc file trong danh sách này, nhắc developer kiểm tra lại working tree (commit hoặc hoàn tác) trước khi kết luận.
Chưa có file thì chạy `sh <package>/AI~/scripts/pr-check.sh`.

## Bước 1 - Lấy diff
```sh
git fetch origin
git diff --stat origin/main...HEAD
git diff origin/main...HEAD -- '*.cs' '*.asmdef'
git diff --name-status origin/main...HEAD
```
Thay `origin/main` bằng nhánh đích. Đọc hết diff, không suy đoán từ tên file.

## Bước 2 - Toàn vẹn asset
- Mỗi `.cs`/thư mục mới có `.meta` đi kèm; mỗi file bị xóa đã xóa cả `.meta`.
- Mọi thay đổi `.unity`, `.prefab`, `ProjectSettings/` phải có lý do trong mô tả PR. Diff lớn bất thường trong các file này là dấu hiệu Unity tự serialize lại hoặc AI sửa nhầm.
- Chạy validator (cần Unity Editor):
  ```sh
  Unity -batchmode -quit -projectPath . -executeMethod Maris.AIGuardrails.Editor.Validators.AssetReferenceValidator.ValidateFromCommandLine
  ```
  Exit code khác 0 = có `Missing Script` hoặc `Missing Reference`. Mỗi lỗi in kèm đường dẫn asset và object.

## Bước 3 - Đổi tên `[SerializeField]`
- Tìm field serialized bị đổi tên/đổi kiểu/xóa trong diff.
- Nếu không có `[FormerlySerializedAs("tênCũ")]`, dữ liệu trong prefab/scene sẽ mất. Xác nhận:
  ```sh
  git grep -n "tênCũ" -- '*.prefab' '*.unity' '*.asset'
  ```
  Còn xuất hiện = **Blocker**.
- Đổi tên class `MonoBehaviour`/`ScriptableObject` hoặc namespace mà không có `[MovedFrom]`/giữ file+GUID cũng là Blocker.

## Bước 4 - Rò rỉ sự kiện, async và vòng đời
- Đối xứng đăng ký/hủy: mỗi `+=` (event, `Action`) hoặc `AddListener` trong `OnEnable`/`Start` phải có `-=`/`RemoveListener` tương ứng ở `OnDisable`/`OnDestroy`.
- Async/Tween/coroutine gắn với GameObject phải truyền `destroyCancellationToken` (hoặc `CancellationTokenSource` hủy theo vòng đời object); `CancellationTokenSource` được `Cancel` + `Dispose`; không `async void` (`MARIS006`); không bắt `Exception` nuốt `OperationCanceledException`. Tác vụ không gắn token vẫn chạy sau khi object bị hủy = Major.
- Subscription static/singleton giữ tham chiếu tới object Unity.
- Handle Addressables/`UnityWebRequest`/`Texture` tạo ra phải được release/dispose.
- Không tìm object bằng chuỗi cứng ở runtime: `Transform.Find("...")`, `GameObject.Find("...")` theo đường dẫn/tên là Major; yêu cầu kéo tham chiếu qua `[SerializeField]`.

## Bước 5 - Ranh giới `.asmdef`
- Diff `.asmdef`: reference mới có tạo vòng phụ thuộc hoặc kéo Runtime phụ thuộc Editor/Test không?
- `using UnityEditor` trong assembly Runtime không bọc `#if UNITY_EDITOR`.
- Namespace mới dùng type từ assembly chưa được reference; code chuyển folder sang assembly khác làm đổi phạm vi truy cập `internal`.

## Bước 6 - Hiệu năng và anti-pattern
Roslyn Analyzer của package đã báo `MARIS001`-`MARIS009` khi biên dịch; đối chiếu cảnh báo trong Unity Console/IDE, đừng chỉ dựa vào đó.
- Cấp phát trong `Update`/`FixedUpdate`/`LateUpdate` (new, LINQ, nối chuỗi, boxing, lambda capture) - `MARIS003`.
- `GetComponent*`, `Camera.main`, `FindObjectOfType*`, `SendMessage` trên đường nóng; `.tag ==` thay vì `CompareTag` (`MARIS005`).
- Chuỗi thô cho `Animator.Set*`/`Play`/`CrossFade`, `Material.Set*` trong vòng lặp khung hình (`MARIS004`); `new WaitForSeconds` trong vòng lặp Coroutine (`MARIS007`).
- Ưu tiên API `NonAlloc` trong hàm chạy liên tục: `Physics.RaycastNonAlloc`, `Physics.OverlapSphereNonAlloc`, `Physics2D.RaycastNonAlloc`, `GetComponents(List<T>)`. Dùng `Physics.RaycastAll`, `Physics.OverlapSphere`, `GetComponents<T>()` trả mảng mới mỗi lần gọi trong `Update`/vòng lặp = Major.
- `public` field trong class (`MARIS002`), hàm vòng đời rỗng (`MARIS008`), `Debug.Log*` còn sót (`MARIS009`).
- Logic nghiệp vụ lẫn trong code UI/transition.
- File vượt 500 dòng (`MARIS001`, không tính dòng trống và `using`) hoặc class làm nhiều việc.
- Comment mới thêm vào code C# (chỉ giữ comment cũ).

## Bước 7 - Phân tích 5 trụ cột và ghi JSON
Dùng toàn bộ phát hiện từ bước 2-6 cộng đọc diff để điền 5 phần. Ghi file `<thư mục gốc dự án>/Temp/maris-pr-review-report.json` (UTF-8, JSON hợp lệ, ghi đè file cũ) bằng công cụ ghi file. Đường dẫn `file` tương đối gốc dự án, dùng `/`; `line` là số nguyên (số dòng trong file sau thay đổi, `1` nếu không xác định). Không thêm khóa ngoài schema. `symbol` là `Class.Method` (hoặc `Class.field`) chứa dòng đó, để người sửa định vị khi số dòng lệch; `item` của `provenance` ghi đúng giá trị/công thức nguyên văn (ví dụ `0.35f`, `count >= 3`) vì nó trở thành default khi tách thành `[SerializeField]`.

```json
{
  "walkthrough": {
    "summary": "1-3 câu: PR làm gì",
    "readingOrder": [{ "order": 1, "layer": "Data|Core|UI", "file": "Assets/...", "note": "vì sao đọc ở bước này" }],
    "behavioralDelta": [{ "area": "tên hành vi", "before": "trước PR", "after": "sau PR" }],
    "mermaid": "sequenceDiagram\n  participant Svc as WelcomeBackService\n  participant Ui as HomeEntryStep\n  Ui->>Svc: Claim(tier)\n  Svc-->>Ui: kết quả (chuỗi rỗng nếu luồng xử lý không đổi)"
  },
  "riskTriage": [{ "level": "Red|Yellow|Green", "file": "", "line": 1, "symbol": "Class.Method", "title": "", "reason": "" }],
  "provenance": [{ "item": "", "file": "", "line": 1, "sourceType": "Codebase|AssetConfig|SpecPrompt|AIInvented", "sourceDetail": "", "symbol": "Class.Method" }],
  "assumptions": [{ "assumption": "", "breakScenario": "", "file": "", "line": 1, "symbol": "Class.Method" }],
  "blastRadius": [{ "script": "Assets/...cs", "affectedAssets": ["Assets/...prefab", "Assets/...unity"] }]
}
```

1. `walkthrough`: `readingOrder` theo luồng phụ thuộc: Data/Interface (`layer` = `Data`) -> Core Logic (`Core`) -> UI Glue (`UI`). `behavioralDelta` mô tả hành vi quan sát được, không mô tả dòng code. `mermaid` chỉ điền khi luồng xử lý/state đổi, xuống dòng bằng `\n`, không bọc code fence. Dashboard vẽ offline trong Unity Editor nên chỉ dùng cú pháp sau (loại khác chỉ xem được ở tab Raw Text):
   - Ưu tiên `sequenceDiagram`: khai báo `participant <Alias> as <ClassName>` với `ClassName` đúng tên class/file `.cs` trong dự án (khớp tên thì bấm vào hộp participant sẽ mở file), alias không có khoảng trắng. Mũi tên `->>`, `-->>`, `->`, `-->` kèm nhãn `: tên phương thức hoặc hành động`; nhóm bằng `alt`/`opt`/`loop`/`else`/`end`; ghi chú bằng `Note over A,B: ...`.
   - Hoặc `flowchart TD` / `flowchart LR`: node `A[Nhãn]`, `A{Điều kiện}`, `A(Nhãn)`, cạnh `A --> B`, `A -->|nhãn| B`, `A -.-> B`. Không dùng `subgraph`, `style`, `click`.
   - Không dùng `stateDiagram`, `classDiagram`, `gantt`; tối đa khoảng 12 participant/node và 25 mũi tên/cạnh để sơ đồ đọc được.
2. `riskTriage`: mức `Red` bắt buộc cho: thay đổi state, đăng ký/hủy sự kiện, thứ tự async/Tween, công thức gameplay, sửa `.asmdef`, và các mục `[AIInvented]` rút từ `provenance` (xem mục 3). `Yellow`: logic nghiệp vụ khác, thay đổi serialize/prefab, API công khai đổi. `Green`: đổi tên, format, refactor an toàn, test. Mỗi mức có `title` ngắn và `reason` nêu bằng chứng trong diff.
3. `provenance` (lập TRƯỚC `riskTriage`): liệt kê MỌI con số/hằng số, công thức/ngưỡng điều kiện, luật logic mới hoặc sửa trong diff (dòng `+`). `sourceType`: `Codebase` (`sourceDetail` = `file:line` nơi giá trị tồn tại), `AssetConfig` (đường dẫn asset/ScriptableObject chứa giá trị), `SpecPrompt` (trích đúng yêu cầu của người dùng/mô tả PR), `AIInvented` (không tìm được nguồn; ghi rõ "AI tự ước lượng" và lý do chọn). Không đoán nguồn: không chứng minh được thì dùng `AIInvented`. Sau khi chốt danh sách này, chỉ các mục `AIInvented` được chuyển sang `riskTriage`: mỗi mục `AIInvented` đúng một mục `Red` có cùng `file` và `line`, `title` bắt đầu bằng `[AIInvented] `. Mục `Codebase`/`AssetConfig`/`SpecPrompt` không đưa vào `riskTriage` chỉ vì là số liệu. Dashboard cảnh báo khi một `AIInvented` không có mục `Red` cùng `file`/`line`, nên số lượng hai tab phải khớp.
4. `assumptions`: giả định ngầm của code mới (thứ tự gọi, non-null, một instance, thread, thứ tự khởi tạo, dữ liệu prefab) kèm `breakScenario` cụ thể khiến nó gãy.
5. `blastRadius`: chép từ mục Blast Radius của context, mỗi script đổi một phần tử; script không bị prefab/scene nào gắn thì `affectedAssets` rỗng. Thiếu mục này trong context thì để mảng rỗng và nói rõ trong tóm tắt.

Phần nào không có dữ liệu thì để mảng rỗng (`mermaid` rỗng). Mở `Tools > Maris AI Guardrails > Review Dashboard` để người review xem trực quan; dashboard tự làm mới khi file đổi.

## Bước 8 - Báo cáo
Mỗi phát hiện một dòng, sắp theo mức độ:
```
[Blocker|Major|Minor] path/to/File.cs:LINE - vấn đề (bằng chứng ngắn) -> cách sửa đề xuất
```
Kết luận cuối: `APPROVE` (không còn Blocker/Major) hoặc `REQUEST CHANGES` kèm danh sách Blocker/Major. Nêu rõ phần nào chưa kiểm tra được (ví dụ không chạy được Unity Editor).
In bản tóm tắt gọn ra chat: số mục Red/Yellow/Green, số mục `AIInvented`, số prefab/scene bị ảnh hưởng và đường dẫn file JSON đã ghi.
