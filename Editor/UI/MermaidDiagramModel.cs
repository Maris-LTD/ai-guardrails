using System.Collections.Generic;

namespace Maris.AIGuardrails.Editor.UI
{
    public enum MermaidDiagramKind
    {
        None,
        Sequence,
        Flowchart,
        Unsupported
    }

    public enum SequenceEventKind
    {
        Message,
        BlockStart,
        BlockElse,
        BlockEnd,
        Note
    }

    public enum ArrowHead
    {
        Filled,
        Open,
        Cross,
        None
    }

    public sealed class SequenceParticipant
    {
        public SequenceParticipant(string id, string label)
        {
            Id = id;
            Label = label;
        }

        public string Id { get; }
        public string Label { get; set; }
    }

    public sealed class SequenceEvent
    {
        public SequenceEventKind Kind;
        public int From = -1;
        public int To = -1;
        public string Text = string.Empty;
        public bool Dashed;
        public ArrowHead Head = ArrowHead.Filled;
    }

    public sealed class FlowNode
    {
        public FlowNode(string id)
        {
            Id = id;
            Label = id;
        }

        public string Id { get; }
        public string Label { get; set; }
        public bool IsDecision { get; set; }
        public int Layer { get; set; }
        public int Order { get; set; }
    }

    public sealed class FlowEdge
    {
        public int From;
        public int To;
        public string Text = string.Empty;
        public bool Dashed;
        public ArrowHead Head = ArrowHead.Filled;
    }

    public sealed class MermaidDiagramModel
    {
        public MermaidDiagramKind Kind { get; set; }
        public string UnsupportedReason { get; set; } = string.Empty;
        public bool HorizontalFlow { get; set; }
        public List<SequenceParticipant> Participants { get; } = new List<SequenceParticipant>();
        public List<SequenceEvent> Events { get; } = new List<SequenceEvent>();
        public List<FlowNode> Nodes { get; } = new List<FlowNode>();
        public List<FlowEdge> Edges { get; } = new List<FlowEdge>();
    }
}
