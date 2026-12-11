# Skill: PR Review (AI tự review diff trước khi merge)

Mục tiêu: tìm lỗi gây hỏng dữ liệu Unity, rò rỉ và vi phạm kiến trúc trong diff của một PR. Chỉ báo lỗi có bằng chứng trong diff; không sửa code khi đang review.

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

## Bước 4 - Rò rỉ sự kiện và async
- Mỗi `+=` (event, `UnityEvent.AddListener`, `Action`) có `-=`/`RemoveListener` đối xứng ở `OnDisable`/`OnDestroy`.
- Async/coroutine: có `CancellationToken` gắn với vòng đời object; `CancellationTokenSource` được `Cancel` + `Dispose`; không `async void` ngoài handler; không bắt `Exception` nuốt `OperationCanceledException`.
- Subscription static/singleton giữ tham chiếu tới object Unity.
- Handle Addressables/`UnityWebRequest`/`Texture` tạo ra phải được release/dispose.

## Bước 5 - Ranh giới `.asmdef`
- Diff `.asmdef`: reference mới có tạo vòng phụ thuộc hoặc kéo Runtime phụ thuộc Editor/Test không?
- `using UnityEditor` trong assembly Runtime không bọc `#if UNITY_EDITOR`.
- Namespace mới dùng type từ assembly chưa được reference; code chuyển folder sang assembly khác làm đổi phạm vi truy cập `internal`.

## Bước 6 - Hiệu năng và anti-pattern
- Cấp phát trong `Update`/`FixedUpdate`/`LateUpdate` (new, LINQ, nối chuỗi, boxing, lambda capture).
- `GetComponent`, `Camera.main`, `Find*`, `SendMessage`, `.tag ==` trên đường nóng.
- Logic nghiệp vụ lẫn trong code UI/transition.
- File vượt 250 dòng hoặc class làm nhiều việc.

## Bước 7 - Báo cáo
Mỗi phát hiện một dòng, sắp theo mức độ:
```
[Blocker|Major|Minor] path/to/File.cs:LINE - vấn đề (bằng chứng ngắn) -> cách sửa đề xuất
```
Kết luận cuối: `APPROVE` (không còn Blocker/Major) hoặc `REQUEST CHANGES` kèm danh sách Blocker/Major. Nêu rõ phần nào chưa kiểm tra được (ví dụ không chạy được Unity Editor).
