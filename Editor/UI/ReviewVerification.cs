using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Maris.AIGuardrails.Editor.UI
{
    [Serializable]
    public sealed class VerifyResult
    {
        public const string FixedStatus = "Fixed";
        public const string PartialStatus = "Partial";
        public const string NotFixedStatus = "NotFixed";

        [SerializeField] private string category;
        [SerializeField] private string file;
        [SerializeField] private string title;
        [SerializeField] private string status;
        [SerializeField] private string detail;

        public string Category => category;
        public string File => file;
        public string Title => title;
        public string Status => status;
        public string Detail => detail;
    }

    [Serializable]
    public sealed class NewIssue : ICodeLocation
    {
        [SerializeField] private string file;
        [SerializeField] private int line;
        [SerializeField] private string title;
        [SerializeField] private string reason;

        public string File => file;
        public int Line => line;
        public string Symbol => null;
        public string Title => title;
        public string Reason => reason;
    }

    [Serializable]
    public sealed class VerifyReport
    {
        [SerializeField] private List<VerifyResult> results = new List<VerifyResult>();
        [SerializeField] private List<NewIssue> newIssues = new List<NewIssue>();

        public IReadOnlyList<VerifyResult> Results => results;
        public IReadOnlyList<NewIssue> NewIssues => newIssues;

        public static VerifyReport TryLoad(string path)
        {
            try
            {
                return JsonUtility.FromJson<VerifyReport>(File.ReadAllText(path));
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    public static class ReviewVerifyPromptBuilder
    {
        public static string Build(IReadOnlyList<FixPromptEntry> entries)
        {
            var builder = new StringBuilder();
            builder.AppendLine("# Kiểm tra lại các mục đã được yêu cầu sửa");
            builder.AppendLine();
            builder.AppendLine("Reviewer đã đánh dấu các mục dưới đây cần sửa và đã (hoặc sắp) sửa bằng agent khác. "
                + "Chỉ ĐỌC code hiện tại (working tree và `git diff`), tuyệt đối không sửa bất kỳ file code nào.");
            builder.AppendLine("Số dòng có thể đã lệch: định vị bằng `Vị trí` và nội dung mục.");
            foreach (var entry in entries)
            {
                AppendEntry(builder, entry);
            }

            builder.AppendLine();
            builder.AppendLine("## Cách đánh giá");
            builder.AppendLine("- `Fixed`: vấn đề không còn và hành động yêu cầu đã được thực hiện. Với `Tách thành [SerializeField]`: giá trị nay là "
                + "field `[SerializeField] private` với default đúng giá trị cũ, và có `[FormerlySerializedAs]` nếu thay field đã serialize.");
            builder.AppendLine("- `Partial`: đã xử lý một phần hoặc xử lý khác yêu cầu.");
            builder.AppendLine("- `NotFixed`: vấn đề vẫn còn hoặc không tìm thấy thay đổi tương ứng.");
            builder.AppendLine("Nếu việc sửa gây ra lỗi mới (đối chiếu quy chuẩn dự án, `MARIS001`-`MARIS009`), ghi vào `newIssues`.");
            builder.AppendLine();
            builder.AppendLine("## Kết quả");
            builder.AppendLine("Ghi `Temp/maris-pr-review-verify.json` (UTF-8, JSON hợp lệ, ghi đè), đúng một phần tử `results` cho mỗi mục, "
                + "chép nguyên văn `category`, `file`, `title` của mục:");
            builder.AppendLine("```json");
            builder.AppendLine("{ \"results\": [{ \"category\": \"Risk\", \"file\": \"Assets/...cs\", \"title\": \"...\", "
                + "\"status\": \"Fixed|Partial|NotFixed\", \"detail\": \"bằng chứng ngắn\" }],");
            builder.AppendLine("  \"newIssues\": [{ \"file\": \"Assets/...cs\", \"line\": 1, \"title\": \"\", \"reason\": \"\" }] }");
            builder.AppendLine("```");
            return builder.ToString();
        }

        private static void AppendEntry(StringBuilder builder, FixPromptEntry entry)
        {
            builder.AppendLine();
            builder.AppendLine("- category: `" + entry.Category + "`, file: `" + entry.File + "`, title: `" + entry.Title + "`");
            if (!string.IsNullOrEmpty(entry.Symbol))
            {
                builder.AppendLine("  - Vị trí: `" + entry.Symbol + "` (dòng cũ " + entry.Line + ")");
            }

            if (!string.IsNullOrEmpty(entry.Detail))
            {
                builder.AppendLine("  - Vấn đề gốc: " + entry.Detail);
            }

            var action = entry.Decision == TriageDecision.Inspector ? "Tách thành [SerializeField]" : "Sửa logic";
            builder.AppendLine("  - Hành động đã yêu cầu: " + action);
            if (entry.Decision == TriageDecision.Inspector && !string.IsNullOrEmpty(entry.Value))
            {
                builder.AppendLine("  - Giá trị gốc (phải thành default): " + entry.Value);
            }

            if (!string.IsNullOrEmpty(entry.Note))
            {
                builder.AppendLine("  - Ghi chú của reviewer: " + entry.Note);
            }
        }
    }
}
