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

        private ReviewTriageStorage triage;
        private string statusMessage;
        private double statusUntil;

        private void LoadTriage()
        {
            triage = ReviewTriageStorage.Load(GitHooksSetup.ProjectRoot(), lastWriteUtc.Ticks);
            if (report != null)
            {
                triage.RetainOnly(CollectTriageKeys());
            }
        }

        private HashSet<string> CollectTriageKeys()
        {
            var keys = new HashSet<string>();
            foreach (var risk in report.RiskTriage)
            {
                keys.Add(ReviewTriageStorage.BuildKey(CategoryRisk, risk.File, risk.Title));
            }

            foreach (var entry in report.Provenance)
            {
                keys.Add(ReviewTriageStorage.BuildKey(CategoryProvenance, entry.File, entry.Item));
            }

            foreach (var entry in report.Assumptions)
            {
                keys.Add(ReviewTriageStorage.BuildKey(CategoryAssumption, entry.File, entry.Assumption));
            }

            return keys;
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
