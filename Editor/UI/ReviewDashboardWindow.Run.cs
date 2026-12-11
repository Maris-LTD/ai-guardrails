using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Maris.AIGuardrails.Editor.UI
{
    public sealed partial class ReviewDashboardWindow
    {
        private const string ConsentKey = "Maris.ClaudeRun.Consent";
        private const string ReviewTools = "Read,Grep,Glob,Write(Temp/maris-pr-review-report.json),"
            + "Bash(git diff *),Bash(git log *),Bash(git show *),Bash(git status *),Bash(git grep *)";
        private const string FixTools = "Read,Edit,Grep";
        private const int LogTailChars = 4000;
        private const int DiffStatMaxChars = 1500;

        private readonly ClaudeCliRunner runner = new ClaudeCliRunner();
        private string claudePath;
        private string lastRunKind;
        private int lastExitCode;
        private string lastDiffStat;
        private bool showRunLog;
        private Vector2 runLogScroll;

        private bool CanStartRun => claudePath != null && !runner.IsActive;

        private void DrawRunButtons()
        {
            using (new EditorGUI.DisabledScope(!CanStartRun))
            {
                var tip = claudePath == null ? "Không tìm thấy lệnh `claude` trong PATH." : "Chạy review bằng Claude Code CLI cục bộ.";
                if (GUILayout.Button(new GUIContent("Run PR Review", tip), EditorStyles.toolbarButton))
                {
                    StartReview();
                }

                if (report != null)
                {
                    var count = CollectFixEntries().Count;
                    using (new EditorGUI.DisabledScope(count == 0))
                    {
                        if (GUILayout.Button(new GUIContent("Run Fix (" + count + ")", "Để Claude tự sửa các mục Sửa/Đưa ra Inspector."),
                            EditorStyles.toolbarButton))
                        {
                            StartFix();
                        }
                    }
                }
            }
        }

        private void DrawRunPanel()
        {
            var root = GitHooksSetup.ProjectRoot();
            if (runner.IsActive)
            {
                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    GUILayout.Label("Đang chạy " + runner.ActiveKind + "... " + (int)runner.Elapsed.TotalSeconds + "s", EditorStyles.boldLabel);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Hủy", GUILayout.Width(60f)))
                    {
                        runner.Cancel();
                    }
                }

                return;
            }

            if (lastRunKind == null)
            {
                return;
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(RunSummary(), EditorStyles.boldLabel);
                    GUILayout.FlexibleSpace();
                    if (lastRunKind == ClaudeCliRunner.FixKind && lastExitCode == 0
                        && GUILayout.Button("Re-run PR Review", GUILayout.Width(130f)))
                    {
                        StartReview();
                    }

                    if (GUILayout.Button("Đóng", GUILayout.Width(50f)))
                    {
                        lastRunKind = null;
                        lastDiffStat = null;
                        return;
                    }
                }

                if (!string.IsNullOrEmpty(lastDiffStat))
                {
                    EditorGUILayout.LabelField("git diff --stat", EditorStyles.miniBoldLabel);
                    EditorGUILayout.LabelField(lastDiffStat, EditorStyles.wordWrappedMiniLabel);
                }

                showRunLog = EditorGUILayout.Foldout(showRunLog, "Log", true);
                if (showRunLog)
                {
                    var log = runner.ReadLogTail(root, lastRunKind, LogTailChars);
                    runLogScroll = EditorGUILayout.BeginScrollView(runLogScroll, GUILayout.MaxHeight(160f));
                    EditorGUILayout.SelectableLabel(string.IsNullOrEmpty(log) ? "(trống)" : log, EditorStyles.textArea,
                        GUILayout.MinHeight(120f));
                    EditorGUILayout.EndScrollView();
                }
            }
        }

        private string RunSummary()
        {
            if (lastExitCode == ClaudeCliRunner.CanceledExitCode)
            {
                return lastRunKind + ": đã hủy";
            }

            return lastRunKind + (lastExitCode == 0 ? ": hoàn tất" : ": lỗi (exit " + lastExitCode + ")");
        }

        private void StartReview()
        {
            if (!ConfirmConsent())
            {
                return;
            }

            PRReviewHelper.Prepare();
            var prompt = "Thực hiện skill `pr-review` cho nhánh hiện tại theo đúng `.claude/skills/pr-review/SKILL.md` "
                + "(nếu thiếu file này thì dùng `" + PackageSkillPath() + "`). "
                + "Context đã chuẩn bị sẵn tại `Temp/maris-pr-review-context.md`. "
                + "Ghi kết quả vào `Temp/maris-pr-review-report.json` đúng schema trong skill. "
                + "Không sửa bất kỳ file nào khác. Chế độ không tương tác: không hỏi lại, nêu điều chưa kiểm tra được trong phần tóm tắt.";
            LaunchRun(ClaudeCliRunner.ReviewKind, prompt, ReviewTools);
        }

        private void StartFix()
        {
            var entries = CollectFixEntries();
            if (entries.Count == 0)
            {
                SetStatus("Chưa có mục nào được chọn Sửa hoặc Đưa ra Inspector.");
                return;
            }

            if (!ConfirmConsent())
            {
                return;
            }

            var root = GitHooksSetup.ProjectRoot();
            var dirty = RunGit(root, "status --porcelain");
            if (!ConfirmFix(entries, dirty))
            {
                return;
            }

            LaunchRun(ClaudeCliRunner.FixKind, ReviewFixPromptBuilder.Build(entries, false), FixTools);
        }

        private bool ConfirmFix(List<FixPromptEntry> entries, string dirtyStatus)
        {
            var files = new List<string>();
            foreach (var entry in entries)
            {
                if (!string.IsNullOrEmpty(entry.File) && !files.Contains(entry.File))
                {
                    files.Add(entry.File);
                }
            }

            var message = new StringBuilder();
            message.AppendLine("Claude sẽ sửa " + entries.Count + " mục trong " + files.Count + " file (chỉ dùng Read, Edit, Grep):");
            for (var i = 0; i < files.Count && i < 12; i++)
            {
                message.AppendLine("- " + files[i]);
            }

            if (files.Count > 12)
            {
                message.AppendLine("- ... và " + (files.Count - 12) + " file khác");
            }

            if (!string.IsNullOrWhiteSpace(dirtyStatus))
            {
                message.AppendLine();
                message.AppendLine("CẢNH BÁO: working tree đang có thay đổi chưa commit; git diff sau khi chạy sẽ lẫn cả chúng.");
            }

            message.AppendLine();
            message.AppendLine("Kết quả không được tự commit.");
            return EditorUtility.DisplayDialog("Run Fix", message.ToString(), "Chạy", "Hủy");
        }

        private bool ConfirmConsent()
        {
            if (EditorPrefs.GetBool(ConsentKey, false))
            {
                return true;
            }

            var accepted = EditorUtility.DisplayDialog("Chạy Claude Code từ dashboard",
                "Dashboard không tự gọi mạng. Nó mở lệnh `claude` cục bộ trên máy bạn; nội dung diff/code liên quan sẽ được CLI "
                + "gửi tới Claude giống như khi bạn tự gõ /pr-review. Chỉ tiếp tục nếu chính sách dự án cho phép.",
                "Đồng ý", "Hủy");
            EditorPrefs.SetBool(ConsentKey, accepted);
            return accepted;
        }

        private void LaunchRun(string kind, string prompt, string tools)
        {
            if (!runner.Start(kind, claudePath, prompt, tools, GitHooksSetup.ProjectRoot(), out var error))
            {
                ShowNotification(new GUIContent("Không chạy được claude: " + error));
                return;
            }

            lastRunKind = null;
            lastDiffStat = null;
            SetStatus("Đã chạy " + kind + " bằng Claude Code CLI.");
        }

        private void PollClaudeRun()
        {
            if (!runner.TryFinish(out var kind, out var exitCode))
            {
                if (runner.IsActive)
                {
                    Repaint();
                }

                return;
            }

            lastRunKind = kind;
            lastExitCode = exitCode;
            lastDiffStat = null;
            if (kind == ClaudeCliRunner.FixKind && exitCode == 0)
            {
                AssetDatabase.Refresh();
                var stat = RunGit(GitHooksSetup.ProjectRoot(), "diff --stat");
                lastDiffStat = stat.Length > DiffStatMaxChars ? stat.Substring(0, DiffStatMaxChars) + "..." : stat.Trim();
            }

            SetStatus(RunSummary());
            Repaint();
        }

        private static string PackageSkillPath()
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(ReviewDashboardWindow).Assembly);
            return package == null ? "AI~/skills/pr-review.md" : Path.Combine(package.resolvedPath, "AI~", "skills", "pr-review.md").Replace('\\', '/');
        }

        private static string RunGit(string root, string arguments)
        {
            var startInfo = new ProcessStartInfo("git", arguments)
            {
                WorkingDirectory = root,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            try
            {
                using (var process = Process.Start(startInfo))
                {
                    var output = process.StandardOutput.ReadToEnd();
                    process.WaitForExit(5000);
                    return output;
                }
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }
    }
}
