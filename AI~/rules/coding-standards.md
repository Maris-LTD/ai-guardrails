# Coding Standards (Unity C#)

Quy tắc ngắn gọn cho AI agent khi viết code trong dự án Unity. Vi phạm bị Roslyn Analyzer (`MARIS001`-`MARIS009`) cảnh báo khi biên dịch, pre-commit hook hoặc bước review PR chặn.

## Đặt tên
- Class, struct, enum, method, property: `PascalCase`. Interface: tiền tố `I`.
- Field private: `camelCase` (hoặc `_camelCase` nếu dự án đã dùng). Hằng số: `PascalCase`.
- Field hiển thị Inspector: `[SerializeField] private`, không dùng `public`.
- Một file một type chính, tên file trùng tên class (bắt buộc với `MonoBehaviour`).
- Không đổi tên field `[SerializeField]` đã có dữ liệu mà không thêm `[FormerlySerializedAs("tênCũ")]`.

## Vòng đời & dọn dẹp
- Đối xứng đăng ký/hủy: mọi đăng ký sự kiện (`+=`, `AddListener`) trong `OnEnable` hoặc `Start` phải có lệnh hủy tương ứng (`-=`, `RemoveListener`) trong `OnDisable` hoặc `OnDestroy`.
- Tác vụ bất đồng bộ hoặc Tween gắn với GameObject phải truyền `destroyCancellationToken` (hoặc `CancellationTokenSource` hủy theo vòng đời object), để không chạy ngầm sau khi object bị vô hiệu hóa hoặc hủy. Hủy và `Dispose` `CancellationTokenSource` trong `OnDisable`/`OnDestroy`.
- Không dùng `async void` (`MARIS006`). Luôn xử lý `OperationCanceledException`.
- Tween, subscription, handle Addressables phải được giải phóng khi object bị tắt/hủy.
- Không tìm object bằng chuỗi cứng ở runtime: không `Transform.Find("...")`, `GameObject.Find("...")` theo đường dẫn/tên vì đứt gãy khi sửa hierarchy Prefab; kéo tham chiếu qua `[SerializeField]`.

## Hiệu năng
- Không cấp phát bộ nhớ trong `Update`/`FixedUpdate`/`LateUpdate`: không `new`, không LINQ, không nối chuỗi, không lambda capture mới mỗi frame.
- Cache `GetComponent`, `Camera.main`, `Transform` ở `Awake`/`Start`. Không dùng `Find*`, `SendMessage`.
- So sánh tag bằng `CompareTag`, không dùng `.tag ==`.
- Trong hàm chạy liên tục ưu tiên API `NonAlloc`: `Physics.RaycastNonAlloc`, `Physics.OverlapSphereNonAlloc`, `Physics2D.RaycastNonAlloc`, `GetComponents(List<T>)`; không dùng API trả về mảng mới mỗi lần gọi. Cache buffer/`List<T>` làm field.
- Không truyền chuỗi thô cho `Animator.Set*`/`Play`/`CrossFade` hay `Material.Set*` trong vòng lặp khung hình: cache bằng `Animator.StringToHash`/`Shader.PropertyToID`.
- Không `new WaitForSeconds(...)` (và các yield instruction khác) trong vòng lặp Coroutine: cache ngoài vòng lặp.
- Không để hàm vòng đời Unity rỗng; không để lại `Debug.Log*`.
- Dùng pool cho object tạo/hủy thường xuyên.

## Tách biệt logic và UI
- Logic nghiệp vụ nằm ngoài `MonoBehaviour` UI; view chỉ hiển thị và phát sự kiện.
- Transition/animation UI (mở, đóng, fade) tách thành component riêng, không trộn vào code xử lý dữ liệu.
- UI không đọc/ghi trực tiếp state game; đi qua model/presenter hoặc event.

## Kiến trúc
- Mỗi class một trách nhiệm; mỗi file `.cs` tối đa 500 dòng (không tính dòng trống và khối `using`).
- Tôn trọng ranh giới `.asmdef`: không thêm reference vòng, không để code `UnityEditor` trong assembly Runtime (bọc `#if UNITY_EDITOR` hoặc đưa vào assembly Editor).
- Không sửa `.unity`, `.prefab`, `ProjectSettings/` bằng tay hoặc script ngoài Editor trừ khi được yêu cầu rõ.
