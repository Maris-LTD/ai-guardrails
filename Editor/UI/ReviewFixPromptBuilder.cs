using System.Collections.Generic;
using System.Text;

namespace Maris.AIGuardrails.Editor.UI
{
    public sealed class FixPromptEntry
    {
        public string File;
        public int Line;
        public string Symbol;
        public string Kind;
        public string Title;
        public string Detail;
        public string Value;
        public IReadOnlyList<string> AffectedAssets;
        public TriageDecision Decision;
        public string Note;
    }

    public static class ReviewFixPromptBuilder
    {
        public static string Build(IReadOnlyList<FixPromptEntry> entries, bool canAsk)
        {
            var order = new List<string>();
            var groups = new Dictionary<string, List<FixPromptEntry>>();
            foreach (var entry in entries)
            {
                var file = string.IsNullOrEmpty(entry.File) ? "(không xác định file)" : entry.File;
                if (!groups.TryGetValue(file, out var list))
                {
                    list = new List<FixPromptEntry>();
                    groups[file] = list;
                    order.Add(file);
                }

                list.Add(entry);
            }

            var builder = new StringBuilder();
            builder.AppendLine("# Yêu cầu chỉnh sửa sau PR review");
            builder.AppendLine();
            builder.AppendLine("Xử lý các mục dưới đây, nhóm theo file. Số dòng có thể đã lệch so với code hiện tại: "
                + "định vị bằng `Vị trí` (class/method) và nội dung mục, không dựa riêng vào số dòng.");
            foreach (var file in order)
            {
                builder.AppendLine();
                builder.AppendLine("## `" + file + "`");
                foreach (var entry in groups[file])
                {
                    AppendEntry(builder, entry, canAsk);
                }
            }

            builder.AppendLine();
            builder.AppendLine("---");
            builder.AppendLine("Tuân thủ quy chuẩn dự án: không thêm comment, không thêm `Debug.Log`, "
                + "giữ thay đổi gọn trong phạm vi yêu cầu, sau khi sửa kiểm tra lại cảnh báo `MARIS001`-`MARIS009`.");
            builder.AppendLine();
            builder.AppendLine(canAsk
                ? "Nếu một mục mơ hồ hoặc không xác định được hành vi đúng từ code và spec thì dừng lại hỏi, không tự đặt giá trị hay logic."
                : "Chế độ không tương tác, không thể hỏi lại: mục nào mơ hồ hoặc không xác định được hành vi đúng thì bỏ qua và nêu lý do, "
                    + "không tự đặt giá trị hay logic.");
            builder.AppendLine("Khi xong, báo lại từng mục: đã xử lý (file đã đổi) hoặc bỏ qua (kèm lý do).");
            return builder.ToString();
        }

        private static void AppendEntry(StringBuilder builder, FixPromptEntry entry, bool canAsk)
        {
            builder.AppendLine();
            builder.AppendLine("- `" + (entry.File ?? string.Empty) + ":" + entry.Line + "` - **" + entry.Kind + "**: " + entry.Title);
            if (!string.IsNullOrEmpty(entry.Symbol))
            {
                builder.AppendLine("  - Vị trí: `" + entry.Symbol + "`");
            }

            if (!string.IsNullOrEmpty(entry.Detail))
            {
                builder.AppendLine("  - Chi tiết: " + entry.Detail);
            }

            if (entry.Decision == TriageDecision.Inspector)
            {
                AppendInspectorAction(builder, entry);
            }
            else
            {
                builder.AppendLine("  - Hành động: Sửa logic");
            }

            if (string.IsNullOrEmpty(entry.Note))
            {
                if (entry.Decision == TriageDecision.Fix)
                {
                    builder.AppendLine(canAsk
                        ? "  - Reviewer chưa nêu hướng sửa: nếu không xác định được hành vi đúng từ code và spec thì hỏi lại, không tự đặt giá trị."
                        : "  - Reviewer chưa nêu hướng sửa: nếu không xác định được hành vi đúng từ code và spec thì bỏ qua mục này và nêu lý do, không tự đặt giá trị.");
                }
            }
            else
            {
                builder.AppendLine("  - Ghi chú của reviewer: " + entry.Note);
            }
        }

        private static void AppendInspectorAction(StringBuilder builder, FixPromptEntry entry)
        {
            builder.AppendLine("  - Hành động: Tách thành [SerializeField]");
            if (!string.IsNullOrEmpty(entry.Value))
            {
                builder.AppendLine("  - Giá trị hiện tại (dùng làm default của field): " + entry.Value);
            }

            builder.AppendLine("  - Đặt tên field theo ý nghĩa nghiệp vụ; field `private`, chỉ hiện ra Inspector bằng `[SerializeField]`. "
                + "Nếu thay thế field đã serialize thì thêm `[FormerlySerializedAs(\"tênCũ\")]`.");
            if (entry.AffectedAssets == null || entry.AffectedAssets.Count == 0)
            {
                return;
            }

            builder.AppendLine("  - Prefab/scene gắn script này, field mới sẽ lấy default nên kiểm tra giá trị đã đúng:");
            foreach (var asset in entry.AffectedAssets)
            {
                builder.AppendLine("    - `" + asset + "`");
            }
        }
    }
}
