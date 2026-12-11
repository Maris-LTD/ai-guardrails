using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Maris.AIGuardrails.Editor.UI
{
    public enum TriageDecision
    {
        Pending = 0,
        Keep = 1,
        Fix = 2,
        Inspector = 3
    }

    [Serializable]
    public sealed class TriageEntry
    {
        [SerializeField] private string key;
        [SerializeField] private TriageDecision decision;
        [SerializeField] private string note;

        public TriageEntry(string key, TriageDecision decision, string note)
        {
            this.key = key;
            this.decision = decision;
            this.note = note;
        }

        public string Key => key;
        public TriageDecision Decision => decision;
        public string Note => note ?? string.Empty;
    }

    [Serializable]
    public sealed class ReviewTriageStorage
    {
        private const string FileName = "maris-pr-review-triage.json";

        [SerializeField] private long reportStamp;
        [SerializeField] private List<TriageEntry> entries = new List<TriageEntry>();

        private string path;

        public static ReviewTriageStorage Load(string projectRoot, long reportStamp)
        {
            var filePath = Path.Combine(projectRoot, "Temp", FileName);
            ReviewTriageStorage loaded = null;
            try
            {
                if (File.Exists(filePath))
                {
                    loaded = JsonUtility.FromJson<ReviewTriageStorage>(File.ReadAllText(filePath));
                }
            }
            catch (Exception)
            {
                loaded = null;
            }

            if (loaded == null || loaded.entries == null)
            {
                loaded = new ReviewTriageStorage();
            }

            if (loaded.reportStamp != reportStamp)
            {
                loaded.KeepOnlyKeepDecisions();
                loaded.reportStamp = reportStamp;
            }

            loaded.path = filePath;
            return loaded;
        }

        public static string BuildKey(string category, string file, string title)
        {
            return category + "|" + file + "|" + title;
        }

        public void RetainOnly(HashSet<string> validKeys)
        {
            var removed = entries.RemoveAll(entry => !validKeys.Contains(entry.Key));
            if (removed > 0)
            {
                Save();
            }
        }

        private void KeepOnlyKeepDecisions()
        {
            entries.RemoveAll(entry => entry.Decision != TriageDecision.Keep);
        }

        public TriageDecision GetDecision(string key)
        {
            var entry = Find(key);
            return entry == null ? TriageDecision.Pending : entry.Decision;
        }

        public string GetNote(string key)
        {
            var entry = Find(key);
            return entry == null ? string.Empty : entry.Note;
        }

        public void Set(string key, TriageDecision decision, string note)
        {
            var index = IndexOf(key);
            var isEmpty = decision == TriageDecision.Pending && string.IsNullOrEmpty(note);
            if (isEmpty)
            {
                if (index >= 0)
                {
                    entries.RemoveAt(index);
                }
            }
            else if (index >= 0)
            {
                entries[index] = new TriageEntry(key, decision, note);
            }
            else
            {
                entries.Add(new TriageEntry(key, decision, note));
            }

            Save();
        }

        private TriageEntry Find(string key)
        {
            var index = IndexOf(key);
            return index >= 0 ? entries[index] : null;
        }

        private int IndexOf(string key)
        {
            for (var i = 0; i < entries.Count; i++)
            {
                if (entries[i].Key == key)
                {
                    return i;
                }
            }

            return -1;
        }

        private void Save()
        {
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, JsonUtility.ToJson(this));
            }
            catch (IOException)
            {
            }
        }
    }
}
