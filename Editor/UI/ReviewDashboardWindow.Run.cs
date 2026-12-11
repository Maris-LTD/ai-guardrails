using System.IO;
using UnityEditor;
using UnityEngine;

namespace Maris.AIGuardrails.Editor.UI
{
    public sealed partial class ReviewDashboardWindow
    {
        private const string ConsentKey = "Maris.ClaudeRun.Consent";
        private const string ReadOnlyGit = "Bash(git diff *),Bash(git log *),Bash(git show *),Bash(git status *),Bash(git grep *)";
        private const string ReviewTools = "Read,Grep,Glob,Write(Temp/maris-pr-review-report.json)," + ReadOnlyGit;
        private const string VerifyTools = "Read,Grep,Glob,Write(Temp/maris-pr-review-verify.json)," + ReadOnlyGit;
        private const int LogTailChars = 4000;

        private readonly ClaudeCliRunner runner = new ClaudeCliRunner();
        private string claudePath;
        private string lastRunKind;
        private int lastExitCode;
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

                if (report == null)
                {
                    return;
                }

                var count = CollectFixEntries().Count;
                using (new EditorGUI.DisabledScope(count == 0))
                {
                    var verifyTip = "Chỉ kiểm tra lại các mục đã chọn Sửa/Đưa ra Inspector xem đã được sửa chưa (chỉ đọc code).";
                    if (GUILayout.Button(new GUIContent("Verify Fixes (" + count + ")", verifyTip), EditorStyles.toolbarButton))
                    {
                        StartVerify();
                    }
                }
            }
        }

        private void DrawRunPanel()
        {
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
                DrawVerifySummary();
                return;
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(RunSummary(), EditorStyles.boldLabel);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Đóng", GUILayout.Width(50f)))
                    {
                        lastRunKind = null;
                        return;
                    }
                }

                DrawVerifySummary();
                showRunLog = EditorGUILayout.Foldout(showRunLog, "Log", true);
                if (showRunLog)
                {
                    var log = runner.ReadLogTail(GitHooksSetup.ProjectRoot(), lastRunKind, LogTailChars);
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

        private void StartVerify()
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

            if (File.Exists(VerifyPath))
            {
                File.Delete(VerifyPath);
            }

            LoadVerification();
            LaunchRun(ClaudeCliRunner.VerifyKind, ReviewVerifyPromptBuilder.Build(entries), VerifyTools);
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
            SetStatus(RunSummary());
            Repaint();
        }

        private static string PackageSkillPath()
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(ReviewDashboardWindow).Assembly);
            return package == null ? "AI~/skills/pr-review.md" : Path.Combine(package.resolvedPath, "AI~", "skills", "pr-review.md").Replace('\\', '/');
        }
    }
}
