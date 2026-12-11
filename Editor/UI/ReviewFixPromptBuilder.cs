using System.Collections.Generic;
using System.Text;

namespace Maris.AIGuardrails.Editor.UI
{
    public sealed class FixPromptEntry
    {
        public string File;
        public int Line;
        public string Kind;
        public string Title;
        public string Detail;
        public TriageDecision Decision;
        public string Note;
    }

    public static class ReviewFixPromptBuilder
    {
        public static string Build(IReadOnlyList<FixPromptEntry> entries)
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
            builder.AppendLine("Xử lý các mục dưới đây, nhóm theo file.");
            foreach (var file in order)
            {
                builder.AppendLine();
                builder.AppendLine("## `" + file + "`");
                foreach (var entry in groups[file])
                {
                    AppendEntry(builder, entry);
                }
            }

            builder.AppendLine();
            builder.AppendLine("---");
            builder.AppendLine("Tuân thủ quy chuẩn dự án: không thêm comment, không thêm `Debug.Log`, "
                + "giữ thay đổi gọn trong phạm vi yêu cầu, sau khi sửa kiểm tra lại cảnh báo `MARIS001`-`MARIS009`.");
            return builder.ToString();
        }

        private static void AppendEntry(StringBuilder builder, FixPromptEntry entry)
        {
            builder.AppendLine();
            builder.AppendLine("- `" + (entry.File ?? string.Empty) + ":" + entry.Line + "` - **" + entry.Kind + "**: " + entry.Title);
            if (!string.IsNullOrEmpty(entry.Detail))
            {
                builder.AppendLine("  - Chi tiết: " + entry.Detail);
            }

            builder.AppendLine("  - Hành động: " + ActionText(entry.Decision));
            if (!string.IsNullOrEmpty(entry.Note))
            {
                builder.AppendLine("  - Ghi chú của reviewer: " + entry.Note);
            }
        }

        private static string ActionText(TriageDecision decision)
        {
            return decision == TriageDecision.Inspector ? "Tách thành [SerializeField]" : "Sửa logic";
        }
    }
}
