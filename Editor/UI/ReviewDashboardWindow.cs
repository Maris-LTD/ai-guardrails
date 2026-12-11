using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Maris.AIGuardrails.Editor.UI
{
    public sealed partial class ReviewDashboardWindow : EditorWindow
    {
        private const string MenuPath = "Tools/Maris AI Guardrails/Review Dashboard";
        private const string ReportFileName = "maris-pr-review-report.json";
        private const double PollIntervalSeconds = 1.0;
        private const string LevelRed = "Red";
        private const string LevelYellow = "Yellow";
        private const string LevelGreen = "Green";
        private const float DiagramMaxHeight = 460f;

        private static readonly string[] TabLabels =
        {
            "Overview & Flow", "Risk Zones", "Numbers & Logic Provenance", "Assumptions & Blast Radius"
        };

        private static readonly Color RedColor = new Color(0.90f, 0.30f, 0.30f);
        private static readonly Color YellowColor = new Color(0.95f, 0.80f, 0.25f);
        private static readonly Color GreenColor = new Color(0.40f, 0.80f, 0.45f);

        [SerializeField] private int tabIndex;
        [SerializeField] private bool showRed = true;
        [SerializeField] private bool showYellow = true;
        [SerializeField] private bool showGreen = true;
        [SerializeField] private bool onlyAIInvented;
        [SerializeField] private bool showRawMermaid;
        [SerializeField] private bool showUnreferenced;
        [SerializeField] private bool hideReviewed = true;

        private readonly Dictionary<string, string> scriptPathCache = new Dictionary<string, string>();
        private readonly MermaidCliRenderer cliRenderer = new MermaidCliRenderer();
        private MermaidDiagramRenderer diagram;
        private string mmdcPath;
        private Vector2 diagramScroll;
        private Vector2 scroll;
        private ReviewReport report;
        private string loadError;
        private string reportPath;
        private DateTime lastWriteUtc;
        private double nextPoll;

        [MenuItem(MenuPath)]
        public static void Open()
        {
            var window = GetWindow<ReviewDashboardWindow>("Review Dashboard");
            window.minSize = new Vector2(520f, 360f);
            window.Show();
        }

        private void OnEnable()
        {
            reportPath = Path.Combine(GitHooksSetup.ProjectRoot(), "Temp", ReportFileName);
            diagram = new MermaidDiagramRenderer
            {
                ParticipantFileResolver = ResolveScriptPath,
                OpenFile = path => OpenLocation(path, 1)
            };
            mmdcPath = MermaidCliRenderer.FindExecutable();
            claudePath = ClaudeCliRunner.FindExecutable();
            Reload();
            EditorApplication.update += Poll;
        }

        private void OnDisable()
        {
            EditorApplication.update -= Poll;
            cliRenderer.Dispose();
        }

        private void Poll()
        {
            if (EditorApplication.timeSinceStartup < nextPoll)
            {
                return;
            }

            nextPoll = EditorApplication.timeSinceStartup + PollIntervalSeconds;
            PollCliRenderer();
            PollClaudeRun();
            if (PollVerification())
            {
                Repaint();
            }

            if (statusMessage != null && EditorApplication.timeSinceStartup > statusUntil)
            {
                statusMessage = null;
                Repaint();
            }

            var stamp = File.Exists(reportPath) ? File.GetLastWriteTimeUtc(reportPath) : DateTime.MinValue;
            if (stamp != lastWriteUtc)
            {
                Reload();
                Repaint();
            }
        }

        private void Reload()
        {
            report = null;
            loadError = null;
            if (!File.Exists(reportPath))
            {
                lastWriteUtc = DateTime.MinValue;
                LoadTriage();
                return;
            }

            lastWriteUtc = File.GetLastWriteTimeUtc(reportPath);
            if (!ReviewReport.TryLoad(reportPath, out report, out loadError))
            {
                report = null;
            }

            LoadTriage();
            LoadVerification();
            scriptPathCache.Clear();
            diagram.SetSource(report == null ? string.Empty : report.Walkthrough.Mermaid);
        }

        private string ResolveScriptPath(string typeName)
        {
            if (string.IsNullOrEmpty(typeName) || !Regex.IsMatch(typeName, @"^[A-Za-z_][A-Za-z0-9_]*$"))
            {
                return null;
            }

            if (scriptPathCache.TryGetValue(typeName, out var cached))
            {
                return cached;
            }

            string found = null;
            foreach (var guid in AssetDatabase.FindAssets(typeName + " t:MonoScript"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == typeName)
                {
                    found = path;
                    break;
                }
            }

            scriptPathCache[typeName] = found;
            return found;
        }

        private void OnGUI()
        {
            DrawToolbar();
            DrawRunPanel();
            if (report == null)
            {
                DrawEmptyState();
                DrawStatusBar();
                return;
            }

            tabIndex = GUILayout.Toolbar(tabIndex, BuildTabLabels());
            DrawReviewedToggle();
            scroll = EditorGUILayout.BeginScrollView(scroll);
            switch (tabIndex)
            {
                case 0:
                    DrawOverview();
                    break;
                case 1:
                    DrawRisk();
                    break;
                case 2:
                    DrawProvenance();
                    break;
                default:
                    DrawAssumptionsAndBlastRadius();
                    break;
            }

            EditorGUILayout.EndScrollView();
            DrawStatusBar();
        }

        private string[] BuildTabLabels()
        {
            var labels = (string[])TabLabels.Clone();
            labels[1] += " (" + CountCategory(CategoryRisk).Open + ")";
            labels[2] += " (" + CountCategory(CategoryProvenance).Open + ")";
            labels[3] += " (" + CountCategory(CategoryAssumption).Open + ")";
            return labels;
        }

        private void DrawReviewedToggle()
        {
            var all = CountAll();
            using (new EditorGUILayout.HorizontalScope())
            {
                var color = GUI.contentColor;
                GUI.contentColor = all.Open > 0 ? YellowColor : GreenColor;
                GUILayout.Label("Còn mở: " + all.Open + " (chưa duyệt " + all.Pending + " | chờ sửa " + all.AwaitingFix + ")",
                    EditorStyles.boldLabel);
                GUI.contentColor = color;
                GUILayout.FlexibleSpace();
                hideReviewed = GUILayout.Toggle(hideReviewed, "Ẩn mục đã Giữ (" + all.Kept + ")");
            }
        }

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("Prepare Context", EditorStyles.toolbarButton))
                {
                    PRReviewHelper.Prepare();
                }

                if (GUILayout.Button("Reload", EditorStyles.toolbarButton))
                {
                    Reload();
                }

                DrawRunButtons();
                if (report != null)
                {
                    var fixCount = CollectFixEntries().Count;
                    if (GUILayout.Button("Copy Fix Prompt (" + fixCount + ")", EditorStyles.toolbarButton))
                    {
                        CopyFixPrompt();
                    }
                }

                GUILayout.FlexibleSpace();
                var status = report == null ? "No report" : "Report: " + lastWriteUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
                GUILayout.Label(status, EditorStyles.miniLabel);
            }
        }

        private void DrawEmptyState()
        {
            var message = loadError != null
                ? "Cannot read Temp/" + ReportFileName + ":\n" + loadError
                : "No review report yet. Click 'Prepare Context', then run /pr-review in Claude Code. "
                    + "The AI writes Temp/" + ReportFileName + " and this window refreshes automatically.";
            EditorGUILayout.HelpBox(message, loadError != null ? MessageType.Error : MessageType.Info);
        }

        private void PingAsset(string path)
        {
            var asset = AssetDatabase.LoadMainAssetAtPath(path.Replace('\\', '/'));
            if (asset == null)
            {
                ShowNotification(new GUIContent("Asset not found: " + path));
                return;
            }

            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }

        private void LocationLink(string label, ICodeLocation location)
        {
            var text = string.IsNullOrEmpty(location.File) ? label : label + "  (" + location.File + ":" + location.Line + ")";
            if (GUILayout.Button(text, EditorStyles.linkLabel))
            {
                OpenLocation(location.File, location.Line);
            }
        }

        private void OpenLocation(string file, int line)
        {
            if (string.IsNullOrEmpty(file))
            {
                return;
            }

            var path = file.Replace('\\', '/');
            var asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (asset == null)
            {
                ShowNotification(new GUIContent("Not found in project: " + path));
                return;
            }

            AssetDatabase.OpenAsset(asset, Mathf.Max(1, line));
        }

        private static void Header(string text)
        {
            GUILayout.Space(6f);
            EditorGUILayout.LabelField(text, EditorStyles.boldLabel);
        }

    }
}
