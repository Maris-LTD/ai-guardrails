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
                var key = ReviewTriageStorage.BuildKey(CategoryRisk, risk.File, risk.Line, risk.Title);
                AddFixEntry(result, key, risk, "Risk " + risk.Level, risk.Title, risk.Reason);
            }

            foreach (var entry in report.Provenance)
            {
                var key = ReviewTriageStorage.BuildKey(CategoryProvenance, entry.File, entry.Line, entry.Item);
                AddFixEntry(result, key, entry, "Provenance " + entry.SourceType, entry.Item, entry.SourceDetail);
            }

            foreach (var entry in report.Assumptions)
            {
                var key = ReviewTriageStorage.BuildKey(CategoryAssumption, entry.File, entry.Line, entry.Assumption);
                AddFixEntry(result, key, entry, "Assumption", entry.Assumption, "Vỡ khi: " + entry.BreakScenario);
            }

            return result;
        }

        private void AddFixEntry(List<FixPromptEntry> target, string key, ICodeLocation location, string kind, string title, string detail)
        {
            var decision = triage.GetDecision(key);
            if (decision != TriageDecision.Fix && decision != TriageDecision.Inspector)
            {
                return;
            }

            target.Add(new FixPromptEntry
            {
                File = location.File,
                Line = location.Line,
                Kind = kind,
                Title = title,
                Detail = detail,
                Decision = decision,
                Note = triage.GetNote(key)
            });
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
