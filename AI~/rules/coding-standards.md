# Coding Standards (Unity C#)

Quy tắc ngắn gọn cho AI agent khi viết code trong dự án Unity. Vi phạm sẽ bị pre-commit hook hoặc bước review PR chặn.

## Đặt tên
- Class, struct, enum, method, property: `PascalCase`. Interface: tiền tố `I`.
- Field private: `camelCase` (hoặc `_camelCase` nếu dự án đã dùng). Hằng số: `PascalCase`.
- Field hiển thị Inspector: `[SerializeField] private`, không dùng `public`.
- Một file một type chính, tên file trùng tên class (bắt buộc với `MonoBehaviour`).
- Không đổi tên field `[SerializeField]` đã có dữ liệu mà không thêm `[FormerlySerializedAs("tênCũ")]`.

## Vòng đời & dọn dẹp
- Đăng ký sự kiện ở `OnEnable`, hủy ở `OnDisable`. Mỗi `+=` phải có `-=` tương ứng.
- Tác vụ async/coroutine dùng `CancellationToken` (ví dụ `destroyCancellationToken`); hủy và `Dispose` `CancellationTokenSource` trong `OnDisable`/`OnDestroy`.
- Không dùng `async void` ngoài event handler. Luôn xử lý `OperationCanceledException`.
- Tween, subscription, handle Addressables phải được giải phóng khi object bị tắt/hủy.

## Hiệu năng
- Không cấp phát bộ nhớ trong `Update`/`FixedUpdate`/`LateUpdate`: không `new`, không LINQ, không nối chuỗi, không lambda capture mới mỗi frame.
- Cache `GetComponent`, `Camera.main`, `Transform` ở `Awake`/`Start`. Không dùng `Find*`, `SendMessage`.
- So sánh tag bằng `CompareTag`, không dùng `.tag ==`.
- Dùng pool cho object tạo/hủy thường xuyên.

## Tách biệt logic và UI
- Logic nghiệp vụ nằm ngoài `MonoBehaviour` UI; view chỉ hiển thị và phát sự kiện.
- Transition/animation UI (mở, đóng, fade) tách thành component riêng, không trộn vào code xử lý dữ liệu.
- UI không đọc/ghi trực tiếp state game; đi qua model/presenter hoặc event.

## Kiến trúc
- Mỗi class một trách nhiệm; file dưới 250 dòng.
- Tôn trọng ranh giới `.asmdef`: không thêm reference vòng, không để code `UnityEditor` trong assembly Runtime (bọc `#if UNITY_EDITOR` hoặc đưa vào assembly Editor).
- Không sửa `.unity`, `.prefab`, `ProjectSettings/` bằng tay hoặc script ngoài Editor trừ khi được yêu cầu rõ.
