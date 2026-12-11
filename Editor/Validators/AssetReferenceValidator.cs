using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Maris.AIGuardrails.Editor.Validators
{
    public static class AssetReferenceValidator
    {
        private const string MenuPath = "Tools/Maris AI Guardrails/Validate Asset References";
        private const string DialogTitle = "Maris AI Guardrails";
        private const string LogPrefix = "[Maris AI Guardrails]";
        private const string ScriptProperty = "m_Script";

        private static readonly string[] SearchFolders = { "Assets" };
        private static readonly List<Component> ComponentBuffer = new List<Component>();

        [MenuItem(MenuPath)]
        public static void ValidateFromMenu()
        {
            var issues = Run();
            foreach (var issue in issues)
            {
                Debug.LogError(issue.ToString(), AssetDatabase.LoadMainAssetAtPath(issue.AssetPath));
            }

            var message = issues.Count == 0
                ? "No missing scripts or broken references found."
                : issues.Count + " issue(s) found. See the Console for details.";
            EditorUtility.DisplayDialog(DialogTitle, message, "OK");
        }

        public static void ValidateFromCommandLine()
        {
            List<Issue> issues;
            try
            {
                issues = Run();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
                return;
            }

            foreach (var issue in issues)
            {
                Debug.LogError(LogPrefix + " " + issue);
            }

            Debug.Log(LogPrefix + " Finished with " + issues.Count + " issue(s).");
            EditorApplication.Exit(issues.Count > 0 ? 1 : 0);
        }

        public static List<string> CollectIssueMessages()
        {
            return Run().ConvertAll(issue => issue.ToString());
        }

        private static List<Issue> Run()
        {
            var issues = new List<Issue>();
            var prefabGuids = AssetDatabase.FindAssets("t:Prefab", SearchFolders);
            var sceneGuids = AssetDatabase.FindAssets("t:Scene", SearchFolders);
            var total = prefabGuids.Length + sceneGuids.Length;
            var done = 0;

            try
            {
                foreach (var guid in prefabGuids)
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    ShowProgress(path, done++, total);
                    ScanPrefab(path, issues);
                }

                foreach (var guid in sceneGuids)
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    ShowProgress(path, done++, total);
                    ScanScene(path, issues);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            return issues;
        }

        private static void ShowProgress(string path, int done, int total)
        {
            if (Application.isBatchMode)
            {
                return;
            }

            EditorUtility.DisplayProgressBar(DialogTitle, path, total == 0 ? 1f : (float)done / total);
        }

        private static void ScanPrefab(string path, List<Issue> issues)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (root == null)
            {
                issues.Add(new Issue(path, path, "Prefab could not be loaded"));
                return;
            }

            ScanHierarchy(root, path, issues);
        }

        private static void ScanScene(string path, List<Issue> issues)
        {
            var existing = SceneManager.GetSceneByPath(path);
            var wasLoaded = existing.IsValid() && existing.isLoaded;
            Scene scene;

            try
            {
                scene = wasLoaded ? existing : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            }
            catch (Exception exception)
            {
                issues.Add(new Issue(path, path, "Scene could not be opened: " + exception.Message));
                return;
            }

            try
            {
                foreach (var root in scene.GetRootGameObjects())
                {
                    ScanHierarchy(root, path, issues);
                }
            }
            finally
            {
                if (!wasLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static void ScanHierarchy(GameObject root, string assetPath, List<Issue> issues)
        {
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
            {
                var gameObject = transform.gameObject;
                var objectPath = HierarchyPath(transform);

                if (PrefabUtility.GetPrefabInstanceStatus(gameObject) == PrefabInstanceStatus.MissingAsset
                    && PrefabUtility.IsOutermostPrefabInstanceRoot(gameObject))
                {
                    issues.Add(new Issue(assetPath, objectPath, "Missing Prefab asset"));
                }

                var missingScripts = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(gameObject);
                if (missingScripts > 0)
                {
                    issues.Add(new Issue(assetPath, objectPath, "Missing Script x" + missingScripts));
                }

                ScanComponents(gameObject, assetPath, objectPath, issues);
            }
        }

        private static void ScanComponents(GameObject gameObject, string assetPath, string objectPath, List<Issue> issues)
        {
            gameObject.GetComponents(ComponentBuffer);
            foreach (var component in ComponentBuffer)
            {
                if (component == null)
                {
                    continue;
                }

                using (var serializedObject = new SerializedObject(component))
                {
                    var iterator = serializedObject.GetIterator();
                    while (iterator.NextVisible(true))
                    {
                        if (!IsBrokenReference(iterator))
                        {
                            continue;
                        }

                        var detail = "Missing Reference: " + component.GetType().Name + "." + iterator.propertyPath;
                        issues.Add(new Issue(assetPath, objectPath, detail));
                    }
                }
            }

            ComponentBuffer.Clear();
        }

        private static bool IsBrokenReference(SerializedProperty property)
        {
            return property.propertyType == SerializedPropertyType.ObjectReference
                   && property.propertyPath != ScriptProperty
                   && property.objectReferenceValue == null
                   && property.objectReferenceInstanceIDValue != 0;
        }

        private static string HierarchyPath(Transform transform)
        {
            var names = new Stack<string>();
            for (var current = transform; current != null; current = current.parent)
            {
                names.Push(current.name);
            }

            return string.Join("/", names);
        }

        private sealed class Issue
        {
            public string AssetPath { get; }
            private readonly string objectPath;
            private readonly string message;

            public Issue(string assetPath, string objectPath, string message)
            {
                AssetPath = assetPath;
                this.objectPath = objectPath;
                this.message = message;
            }

            public override string ToString()
            {
                return AssetPath + " :: " + objectPath + " :: " + message;
            }
        }
    }
}
