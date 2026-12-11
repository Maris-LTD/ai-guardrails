using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Maris.AIGuardrails.Editor.UI
{
    public sealed partial class ReviewDashboardWindow
    {
        private const string CategoryRisk = "Risk";
        private const string CategoryProvenance = "Provenance";
        private const string CategoryAssumption = "Assumption";
        private const float KeepAlpha = 0.45f;
        private const double StatusSeconds = 6.0;

        private static readonly string[] DecisionLabels = { "Chưa duyệt", "Giữ", "Sửa", "Đưa ra Inspector" };

        private struct TriageCounts
        {
            public int Pending;
            public int AwaitingFix;
            public int Kept;
            public int Open => Pending + AwaitingFix;
        }

        private ReviewTriageStorage triage;
        private string statusMessage;
        private double statusUntil;

        private void LoadTriage()
        {
            triage = ReviewTriageStorage.Load(GitHooksSetup.ProjectRoot(), lastWriteUtc.Ticks);
        }

        private IEnumerable<string> KeysOf(string category)
        {
            switch (category)
            {
                case CategoryRisk:
                    foreach (var risk in report.RiskTriage)
                    {
                        yield return ReviewTriageStorage.BuildKey(CategoryRisk, risk.File, risk.Title);
                    }

                    break;
                case CategoryProvenance:
                    foreach (var entry in report.Provenance)
                    {
                        yield return ReviewTriageStorage.BuildKey(CategoryProvenance, entry.File, entry.Item);
                    }

                    break;
                default:
                    foreach (var entry in report.Assumptions)
                    {
                        yield return ReviewTriageStorage.BuildKey(CategoryAssumption, entry.File, entry.Assumption);
                    }

                    break;
            }
        }

        private TriageCounts CountCategory(string category)
        {
            var counts = new TriageCounts();
            foreach (var key in KeysOf(category))
            {
                var decision = triage.GetDecision(key);
                if (decision == TriageDecision.Keep)
                {
                    counts.Kept++;
                }
                else if (decision == TriageDecision.Pending)
                {
                    counts.Pending++;
                }
                else if (!IsVerifiedFixed(key))
                {
                    counts.AwaitingFix++;
                }
            }

            return counts;
        }

        private TriageCounts CountAll()
        {
            var total = new TriageCounts();
            foreach (var category in new[] { CategoryRisk, CategoryProvenance, CategoryAssumption })
            {
                var counts = CountCategory(category);
                total.Pending += counts.Pending;
                total.AwaitingFix += counts.AwaitingFix;
                total.Kept += counts.Kept;
            }

            return total;
        }

        private bool IsVerifiedFixed(string key)
        {
            return verifyResults.TryGetValue(key, out var result) && result.Status == VerifyResult.FixedStatus;
        }

        private bool IsHiddenAsReviewed(string key)
        {
            return hideReviewed && triage.GetDecision(key) == TriageDecision.Keep;
        }

        private Color BeginTriageCard(string key)
        {
            var previous = GUI.color;
            if (triage.GetDecision(key) == TriageDecision.Keep)
            {
                GUI.color = new Color(previous.r, previous.g, previous.b, KeepAlpha);
            }

            return previous;
        }

        private void DrawTriageBar(string key)
        {
            var decision = triage.GetDecision(key);
            var note = triage.GetNote(key);
            DrawVerifyResult(key);
            EditorGUI.BeginChangeCheck();
            var picked = (TriageDecision)GUILayout.Toolbar((int)decision, DecisionLabels, EditorStyles.miniButton);
            var newNote = EditorGUILayout.TextField("Ghi chú", note);
            if (EditorGUI.EndChangeCheck())
            {
                triage.Set(key, picked, newNote);
            }
        }

        private List<FixPromptEntry> CollectFixEntries()
        {
            var result = new List<FixPromptEntry>();
            foreach (var risk in report.RiskTriage)
            {
                var key = ReviewTriageStorage.BuildKey(CategoryRisk, risk.File, risk.Title);
                AddFixEntry(result, key, CategoryRisk, risk, "Risk " + risk.Level, risk.Title, risk.Reason, null);
            }

            foreach (var entry in report.Provenance)
            {
                var key = ReviewTriageStorage.BuildKey(CategoryProvenance, entry.File, entry.Item);
                AddFixEntry(result, key, CategoryProvenance, entry, "Provenance " + entry.SourceType, entry.Item, entry.SourceDetail, entry.Item);
            }

            foreach (var entry in report.Assumptions)
            {
                var key = ReviewTriageStorage.BuildKey(CategoryAssumption, entry.File, entry.Assumption);
                AddFixEntry(result, key, CategoryAssumption, entry, "Assumption", entry.Assumption, "Vỡ khi: " + entry.BreakScenario, null);
            }

            return result;
        }

        private void AddFixEntry(List<FixPromptEntry> target, string key, string category, ICodeLocation location, string kind, string title, string detail, string value)
        {
            var decision = triage.GetDecision(key);
            if (decision != TriageDecision.Fix && decision != TriageDecision.Inspector)
            {
                return;
            }

            target.Add(new FixPromptEntry
            {
                Category = category,
                File = location.File,
                Line = location.Line,
                Kind = kind,
                Title = title,
                Detail = detail,
                Symbol = location.Symbol,
                Value = value,
                AffectedAssets = FindAffectedAssets(location.File),
                Decision = decision,
                Note = triage.GetNote(key)
            });
        }

        private IReadOnlyList<string> FindAffectedAssets(string file)
        {
            foreach (var item in report.BlastRadius)
            {
                if (item.Script == file)
                {
                    return item.AffectedAssets;
                }
            }

            return Array.Empty<string>();
        }

        private void CopyFixPrompt()
        {
            var entries = CollectFixEntries();
            if (entries.Count == 0)
            {
                SetStatus("Chưa có mục nào được chọn Sửa hoặc Đưa ra Inspector.");
                return;
            }

            EditorGUIUtility.systemCopyBuffer = ReviewFixPromptBuilder.Build(entries);
            SetStatus("Đã chép Fix Prompt (" + entries.Count + " mục) vào clipboard.");
        }

        private void SetStatus(string message)
        {
            statusMessage = message;
            statusUntil = EditorApplication.timeSinceStartup + StatusSeconds;
            Repaint();
        }

        private void DrawStatusBar()
        {
            if (string.IsNullOrEmpty(statusMessage))
            {
                return;
            }

            if (EditorApplication.timeSinceStartup > statusUntil)
            {
                statusMessage = null;
                return;
            }

            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                GUILayout.Label(statusMessage, EditorStyles.miniLabel);
            }
        }
    }
}
