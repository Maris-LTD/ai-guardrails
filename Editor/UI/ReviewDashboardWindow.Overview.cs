using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Maris.AIGuardrails.Editor.UI
{
    public sealed partial class ReviewDashboardWindow
    {
        private void DrawOverview()
        {
            var walkthrough = report.Walkthrough;
            if (!string.IsNullOrEmpty(walkthrough.Summary))
            {
                EditorGUILayout.HelpBox(walkthrough.Summary, MessageType.None);
            }

            Header("Behavioral Delta");
            foreach (var delta in walkthrough.BehavioralDelta)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(delta.Area, EditorStyles.boldLabel);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        DrawColumn("Before", delta.Before, RedColor);
                        DrawColumn("After", delta.After, GreenColor);
                    }
                }
            }

            Header("Flow Diagram");
            DrawDiagramToolbar(walkthrough.Mermaid);
            if (string.IsNullOrEmpty(walkthrough.Mermaid))
            {
                EditorGUILayout.LabelField("No flow change.", EditorStyles.miniLabel);
            }
            else if (showRawMermaid)
            {
                EditorGUILayout.SelectableLabel(walkthrough.Mermaid, EditorStyles.textArea,
                    GUILayout.MinHeight(Mathf.Min(260f, 16f * (CountLines(walkthrough.Mermaid) + 1))));
            }
            else
            {
                diagram.DrawScrollable(ref diagramScroll, DiagramMaxHeight);
            }

            Header("Reading Order");
            var steps = new List<ReadingStep>(walkthrough.ReadingOrder);
            steps.Sort((a, b) => a.Order.CompareTo(b.Order));
            foreach (var step in steps)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(step.Order + ".", GUILayout.Width(24f));
                    GUILayout.Label("[" + step.Layer + "]", GUILayout.Width(80f));
                    if (GUILayout.Button(step.File, EditorStyles.linkLabel))
                    {
                        if (IsSceneOrPrefab(step.File))
                        {
                            PingAsset(step.File);
                        }
                        else
                        {
                            OpenLocation(step.File, 1);
                        }
                    }
                }

                if (!string.IsNullOrEmpty(step.Note))
                {
                    EditorGUILayout.LabelField(step.Note, EditorStyles.wordWrappedMiniLabel);
                }
            }
        }

        private void DrawDiagramToolbar(string mermaid)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                showRawMermaid = GUILayout.Toolbar(showRawMermaid ? 1 : 0, new[] { "Diagram", "Raw Text" }, GUILayout.Width(180f)) == 1;
                using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(mermaid)))
                {
                    if (GUILayout.Button("Copy Mermaid", GUILayout.Width(110f)))
                    {
                        GUIUtility.systemCopyBuffer = mermaid;
                    }

                    if (mmdcPath != null)
                    {
                        using (new EditorGUI.DisabledScope(cliRenderer.IsRunning))
                        {
                            if (GUILayout.Button(cliRenderer.IsRunning ? "Rendering..." : "Render Local mmdc", GUILayout.Width(130f)))
                            {
                                StartCliRender(mermaid);
                            }
                        }
                    }
                }

                GUILayout.FlexibleSpace();
            }
        }

        private void StartCliRender(string mermaid)
        {
            var tempDirectory = Path.Combine(GitHooksSetup.ProjectRoot(), "Temp");
            if (!cliRenderer.Start(mmdcPath, mermaid, tempDirectory, out var error))
            {
                ShowNotification(new GUIContent("Cannot start mmdc: " + error));
            }
        }

        private void PollCliRenderer()
        {
            if (!cliRenderer.TryComplete(out var succeeded, out var error))
            {
                return;
            }

            if (succeeded)
            {
                ShowNotification(new GUIContent("Rendered " + cliRenderer.OutputPath));
                EditorUtility.OpenWithDefaultApp(cliRenderer.OutputPath);
            }
            else
            {
                ShowNotification(new GUIContent("mmdc failed: " + error));
            }

            Repaint();
        }

        private static bool IsSceneOrPrefab(string path)
        {
            return !string.IsNullOrEmpty(path)
                && (path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase));
        }

        private static void DrawColumn(string title, string body, Color color)
        {
            using (new EditorGUILayout.VerticalScope())
            {
                var previous = GUI.contentColor;
                GUI.contentColor = color;
                EditorGUILayout.LabelField(title, EditorStyles.miniBoldLabel);
                GUI.contentColor = previous;
                EditorGUILayout.LabelField(body, EditorStyles.wordWrappedLabel);
            }
        }

        private static int CountLines(string text)
        {
            var count = 1;
            foreach (var character in text)
            {
                count += character == '\n' ? 1 : 0;
            }

            return count;
        }
    }
}
