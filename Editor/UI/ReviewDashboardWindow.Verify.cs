using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Maris.AIGuardrails.Editor.UI
{
    public sealed partial class ReviewDashboardWindow
    {
        private const string VerifyFileName = "maris-pr-review-verify.json";

        private readonly Dictionary<string, VerifyResult> verifyResults = new Dictionary<string, VerifyResult>();
        private readonly List<NewIssue> verifyNewIssues = new List<NewIssue>();
        private DateTime verifyWriteUtc;

        private string VerifyPath => Path.Combine(GitHooksSetup.ProjectRoot(), "Temp", VerifyFileName);

        private void LoadVerification()
        {
            verifyResults.Clear();
            verifyNewIssues.Clear();
            var path = VerifyPath;
            if (!File.Exists(path))
            {
                verifyWriteUtc = DateTime.MinValue;
                return;
            }

            verifyWriteUtc = File.GetLastWriteTimeUtc(path);
            if (verifyWriteUtc < lastWriteUtc)
            {
                return;
            }

            var loaded = VerifyReport.TryLoad(path);
            if (loaded == null)
            {
                return;
            }

            foreach (var result in loaded.Results)
            {
                verifyResults[ReviewTriageStorage.BuildKey(result.Category, result.File, result.Title)] = result;
            }

            verifyNewIssues.AddRange(loaded.NewIssues);
        }

        private bool PollVerification()
        {
            var path = VerifyPath;
            var stamp = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
            if (stamp == verifyWriteUtc)
            {
                return false;
            }

            LoadVerification();
            return true;
        }

        private void DrawVerifyResult(string key)
        {
            if (!verifyResults.TryGetValue(key, out var result))
            {
                return;
            }

            Color color;
            switch (result.Status)
            {
                case VerifyResult.FixedStatus:
                    color = GreenColor;
                    break;
                case VerifyResult.PartialStatus:
                    color = YellowColor;
                    break;
                default:
                    color = RedColor;
                    break;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                Chip(result.Status, color);
                EditorGUILayout.LabelField(result.Detail, EditorStyles.wordWrappedMiniLabel);
            }
        }

        private void DrawVerifySummary()
        {
            var fixedCount = 0;
            var partial = 0;
            var notFixed = 0;
            foreach (var result in verifyResults.Values)
            {
                fixedCount += result.Status == VerifyResult.FixedStatus ? 1 : 0;
                partial += result.Status == VerifyResult.PartialStatus ? 1 : 0;
                notFixed += result.Status != VerifyResult.FixedStatus && result.Status != VerifyResult.PartialStatus ? 1 : 0;
            }

            if (verifyResults.Count == 0 && verifyNewIssues.Count == 0)
            {
                return;
            }

            EditorGUILayout.LabelField("Verify: Fixed " + fixedCount + " | Partial " + partial + " | NotFixed " + notFixed
                + " | New issues " + verifyNewIssues.Count, EditorStyles.miniBoldLabel);
            foreach (var issue in verifyNewIssues)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    LocationLink("New issue: " + issue.Title, issue);
                    EditorGUILayout.LabelField(issue.Reason, EditorStyles.wordWrappedMiniLabel);
                }
            }
        }
    }
}
