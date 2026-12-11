using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Maris.AIGuardrails.Editor.UI
{
    public interface ICodeLocation
    {
        string File { get; }
        int Line { get; }
        string Symbol { get; }
    }

    [Serializable]
    public sealed class ReadingStep
    {
        [SerializeField] private int order;
        [SerializeField] private string layer;
        [SerializeField] private string file;
        [SerializeField] private string note;

        public int Order => order;
        public string Layer => layer;
        public string File => file;
        public string Note => note;
    }

    [Serializable]
    public sealed class BehaviorDelta
    {
        [SerializeField] private string area;
        [SerializeField] private string before;
        [SerializeField] private string after;

        public string Area => area;
        public string Before => before;
        public string After => after;
    }

    [Serializable]
    public sealed class WalkthroughSection
    {
        [SerializeField] private string summary;
        [SerializeField] private List<ReadingStep> readingOrder = new List<ReadingStep>();
        [SerializeField] private List<BehaviorDelta> behavioralDelta = new List<BehaviorDelta>();
        [SerializeField] private string mermaid;

        public string Summary => summary;
        public IReadOnlyList<ReadingStep> ReadingOrder => readingOrder;
        public IReadOnlyList<BehaviorDelta> BehavioralDelta => behavioralDelta;
        public string Mermaid => mermaid;
    }

    [Serializable]
    public sealed class RiskItem : ICodeLocation
    {
        [SerializeField] private string level;
        [SerializeField] private string file;
        [SerializeField] private int line;
        [SerializeField] private string title;
        [SerializeField] private string reason;
        [SerializeField] private string symbol;

        public string Level => level;
        public string File => file;
        public int Line => line;
        public string Title => title;
        public string Reason => reason;
        public string Symbol => symbol;
    }

    [Serializable]
    public sealed class ProvenanceItem : ICodeLocation
    {
        public const string AIInventedSource = "AIInvented";

        [SerializeField] private string item;
        [SerializeField] private string file;
        [SerializeField] private int line;
        [SerializeField] private string sourceType;
        [SerializeField] private string sourceDetail;
        [SerializeField] private string symbol;

        public string Item => item;
        public string File => file;
        public int Line => line;
        public string SourceType => sourceType;
        public string SourceDetail => sourceDetail;
        public string Symbol => symbol;
        public bool IsAIInvented => string.Equals(sourceType, AIInventedSource, StringComparison.OrdinalIgnoreCase);
    }

    [Serializable]
    public sealed class AssumptionItem : ICodeLocation
    {
        [SerializeField] private string assumption;
        [SerializeField] private string breakScenario;
        [SerializeField] private string file;
        [SerializeField] private int line;
        [SerializeField] private string symbol;

        public string Assumption => assumption;
        public string BreakScenario => breakScenario;
        public string Symbol => symbol;
        public string File => file;
        public int Line => line;
    }

    [Serializable]
    public sealed class BlastRadiusItem
    {
        [SerializeField] private string script;
        [SerializeField] private List<string> affectedAssets = new List<string>();

        public string Script => script;
        public IReadOnlyList<string> AffectedAssets => affectedAssets;
    }

    [Serializable]
    public sealed class ReviewReport
    {
        [SerializeField] private WalkthroughSection walkthrough = new WalkthroughSection();
        [SerializeField] private List<RiskItem> riskTriage = new List<RiskItem>();
        [SerializeField] private List<ProvenanceItem> provenance = new List<ProvenanceItem>();
        [SerializeField] private List<AssumptionItem> assumptions = new List<AssumptionItem>();
        [SerializeField] private List<BlastRadiusItem> blastRadius = new List<BlastRadiusItem>();

        public WalkthroughSection Walkthrough => walkthrough ?? (walkthrough = new WalkthroughSection());
        public IReadOnlyList<RiskItem> RiskTriage => riskTriage;
        public IReadOnlyList<ProvenanceItem> Provenance => provenance;
        public IReadOnlyList<AssumptionItem> Assumptions => assumptions;
        public IReadOnlyList<BlastRadiusItem> BlastRadius => blastRadius;

        public static bool TryLoad(string path, out ReviewReport report, out string error)
        {
            report = null;
            error = null;
            try
            {
                report = JsonUtility.FromJson<ReviewReport>(File.ReadAllText(path));
                if (report == null)
                {
                    error = "Report file is empty or not a JSON object.";
                    return false;
                }

                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }
    }
}
