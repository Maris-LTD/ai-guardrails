using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Maris.AIGuardrails.Editor.UI
{
    public sealed partial class ReviewDashboardWindow
    {
        private void DrawRisk()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                showRed = LevelToggle(showRed, LevelRed, RedColor);
                showYellow = LevelToggle(showYellow, LevelYellow, YellowColor);
                showGreen = LevelToggle(showGreen, LevelGreen, GreenColor);
            }

            var missingRed = CountInventedWithoutRed();
            if (missingRed > 0)
            {
                EditorGUILayout.HelpBox(missingRed + " AIInvented item(s) in Provenance have no matching Red risk (same file and line).", MessageType.Warning);
            }

            foreach (var level in new[] { LevelRed, LevelYellow, LevelGreen })
            {
                if (!IsLevelVisible(level))
                {
                    continue;
                }

                foreach (var risk in report.RiskTriage)
                {
                    if (!string.Equals(risk.Level, level, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var riskKey = ReviewTriageStorage.BuildKey(CategoryRisk, risk.File, risk.Title);
                    if (IsHiddenAsReviewed(riskKey))
                    {
                        continue;
                    }

                    var riskColor = BeginTriageCard(riskKey);
                    using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            Chip(level, LevelColor(level));
                            LocationLink(risk.Title, risk);
                        }

                        EditorGUILayout.LabelField(risk.Reason, EditorStyles.wordWrappedLabel);
                        DrawTriageBar(riskKey);
                    }

                    GUI.color = riskColor;
                }
            }
        }

        private void DrawProvenance()
        {
            var inventedCount = 0;
            foreach (var entry in report.Provenance)
            {
                inventedCount += entry.IsAIInvented ? 1 : 0;
            }

            onlyAIInvented = EditorGUILayout.ToggleLeft("Only AIInvented (" + inventedCount + " / " + report.Provenance.Count + ")", onlyAIInvented);
            foreach (var entry in report.Provenance)
            {
                if (onlyAIInvented && !entry.IsAIInvented)
                {
                    continue;
                }

                var provKey = ReviewTriageStorage.BuildKey(CategoryProvenance, entry.File, entry.Item);
                if (IsHiddenAsReviewed(provKey))
                {
                    continue;
                }

                var provColor = BeginTriageCard(provKey);
                var previous = GUI.backgroundColor;
                GUI.backgroundColor = entry.IsAIInvented ? RedColor : previous;
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    GUI.backgroundColor = previous;
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        Chip(entry.SourceType, entry.IsAIInvented ? RedColor : GreenColor);
                        LocationLink(entry.Item, entry);
                    }

                    EditorGUILayout.LabelField(entry.SourceDetail, EditorStyles.wordWrappedMiniLabel);
                    DrawTriageBar(provKey);
                }

                GUI.color = provColor;
            }
        }

        private void DrawAssumptionsAndBlastRadius()
        {
            Header("Implicit Assumptions");
            foreach (var entry in report.Assumptions)
            {
                var assumptionKey = ReviewTriageStorage.BuildKey(CategoryAssumption, entry.File, entry.Assumption);
                if (IsHiddenAsReviewed(assumptionKey))
                {
                    continue;
                }

                var assumptionColor = BeginTriageCard(assumptionKey);
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    LocationLink(entry.Assumption, entry);
                    EditorGUILayout.LabelField("Breaks when: " + entry.BreakScenario, EditorStyles.wordWrappedLabel);
                    DrawTriageBar(assumptionKey);
                }

                GUI.color = assumptionColor;
            }

            Header("Blast Radius");
            var unreferenced = new List<BlastRadiusItem>();
            foreach (var item in report.BlastRadius)
            {
                if (item.AffectedAssets.Count == 0)
                {
                    unreferenced.Add(item);
                    continue;
                }

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    if (GUILayout.Button(item.Script, EditorStyles.linkLabel))
                    {
                        OpenLocation(item.Script, 1);
                    }

                    foreach (var path in item.AffectedAssets)
                    {
                        DrawAssetRow(path);
                    }
                }
            }

            if (unreferenced.Count == 0)
            {
                return;
            }

            showUnreferenced = EditorGUILayout.Foldout(showUnreferenced,
                "Scripts without prefab/scene references (" + unreferenced.Count + ")", true);
            if (!showUnreferenced)
            {
                return;
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                foreach (var item in unreferenced)
                {
                    if (GUILayout.Button(item.Script, EditorStyles.linkLabel))
                    {
                        OpenLocation(item.Script, 1);
                    }
                }
            }
        }

        private void DrawAssetRow(string path)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(16f);
                if (GUILayout.Button(path, EditorStyles.linkLabel))
                {
                    PingAsset(path);
                }

                if (GUILayout.Button("Open", GUILayout.Width(50f)))
                {
                    var asset = AssetDatabase.LoadMainAssetAtPath(path);
                    if (asset == null)
                    {
                        ShowNotification(new GUIContent("Asset not found: " + path));
                    }
                    else
                    {
                        AssetDatabase.OpenAsset(asset);
                    }
                }
            }
        }

        private int CountInventedWithoutRed()
        {
            var missing = 0;
            foreach (var entry in report.Provenance)
            {
                if (!entry.IsAIInvented)
                {
                    continue;
                }

                var matched = false;
                foreach (var risk in report.RiskTriage)
                {
                    matched |= string.Equals(risk.Level, LevelRed, StringComparison.OrdinalIgnoreCase)
                        && risk.File == entry.File && risk.Line == entry.Line;
                }

                missing += matched ? 0 : 1;
            }

            return missing;
        }

        private int CountLevel(string level)
        {
            var count = 0;
            foreach (var risk in report.RiskTriage)
            {
                count += string.Equals(risk.Level, level, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            }

            return count;
        }

        private bool LevelToggle(bool value, string level, Color color)
        {
            var previous = GUI.contentColor;
            GUI.contentColor = color;
            var result = GUILayout.Toggle(value, level + " (" + CountLevel(level) + ")", EditorStyles.toolbarButton);
            GUI.contentColor = previous;
            return result;
        }

        private bool IsLevelVisible(string level)
        {
            switch (level)
            {
                case LevelRed:
                    return showRed;
                case LevelYellow:
                    return showYellow;
                default:
                    return showGreen;
            }
        }

        private static Color LevelColor(string level)
        {
            switch (level)
            {
                case LevelRed:
                    return RedColor;
                case LevelYellow:
                    return YellowColor;
                default:
                    return GreenColor;
            }
        }

        private static void Chip(string text, Color color)
        {
            var previous = GUI.backgroundColor;
            GUI.backgroundColor = color;
            GUILayout.Label(text, EditorStyles.miniButton, GUILayout.Width(84f));
            GUI.backgroundColor = previous;
        }
    }
}
