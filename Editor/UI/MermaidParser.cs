using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Maris.AIGuardrails.Editor.UI
{
    public static class MermaidParser
    {
        private static readonly Regex ParticipantPattern = new Regex(@"^(?:participant|actor)\s+(\S+)(?:\s+as\s+(.+))?$", RegexOptions.Compiled);
        private static readonly Regex MessagePattern = new Regex(@"^(\S+?)\s*(-->>|->>|-->|->|--x|-x)\s*[+-]?(\S+?)\s*:\s*(.*)$", RegexOptions.Compiled);
        private static readonly Regex NotePattern = new Regex(@"^note\s+(?:over|left of|right of)\s+([^:]+):\s*(.*)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex BlockStartPattern = new Regex(@"^(alt|opt|loop|par|critical|break|rect)\b\s*(.*)$", RegexOptions.Compiled);
        private static readonly Regex BlockElsePattern = new Regex(@"^(else|and|option)\b\s*(.*)$", RegexOptions.Compiled);
        private static readonly Regex FlowHeaderPattern = new Regex(@"^(?:flowchart|graph)\s*(TD|TB|BT|LR|RL)?", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex FlowNodePattern = new Regex(
            @"\G\s*(?<id>[A-Za-z_][A-Za-z0-9_]*)(?:\[+(?<l1>[^\]]*)\]+|\(+(?<l2>[^)]*)\)+|\{+(?<l3>[^}]*)\}+)?",
            RegexOptions.Compiled);
        private static readonly Regex FlowEdgePattern = new Regex(
            @"\G\s*(?:--\s+(?<t2>[^>|]+?)\s+-->|(?<arrow>-->|---|-\.->|\.->|==>|--x|--o|-\.-))\s*(?:\|(?<t1>[^|]*)\|)?",
            RegexOptions.Compiled);

        public static MermaidDiagramModel Parse(string source)
        {
            var model = new MermaidDiagramModel();
            var lines = new List<string>();
            foreach (var raw in (source ?? string.Empty).Replace("\r", string.Empty).Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("%%", StringComparison.Ordinal) || line.StartsWith("```", StringComparison.Ordinal))
                {
                    continue;
                }

                lines.Add(line);
            }

            if (lines.Count == 0)
            {
                return model;
            }

            var header = lines[0];
            lines.RemoveAt(0);
            if (header.StartsWith("sequenceDiagram", StringComparison.OrdinalIgnoreCase))
            {
                model.Kind = MermaidDiagramKind.Sequence;
                ParseSequence(model, lines);
                return model;
            }

            var flowHeader = FlowHeaderPattern.Match(header);
            if (flowHeader.Success)
            {
                model.Kind = MermaidDiagramKind.Flowchart;
                var direction = flowHeader.Groups[1].Value.ToUpperInvariant();
                model.HorizontalFlow = direction == "LR" || direction == "RL";
                ParseFlowchart(model, lines);
                return model;
            }

            model.Kind = MermaidDiagramKind.Unsupported;
            model.UnsupportedReason = "Offline renderer supports sequenceDiagram and flowchart TD/LR only. Use Raw Text for: " + header;
            return model;
        }

        private static void ParseSequence(MermaidDiagramModel model, List<string> lines)
        {
            foreach (var line in lines)
            {
                var participant = ParticipantPattern.Match(line);
                if (participant.Success)
                {
                    var id = participant.Groups[1].Value;
                    var label = participant.Groups[2].Success ? participant.Groups[2].Value.Trim() : id;
                    var existing = FindParticipant(model, id);
                    if (existing >= 0)
                    {
                        model.Participants[existing].Label = label;
                    }
                    else
                    {
                        model.Participants.Add(new SequenceParticipant(id, label));
                    }

                    continue;
                }

                var note = NotePattern.Match(line);
                if (note.Success)
                {
                    var targets = note.Groups[1].Value.Split(',');
                    var first = EnsureParticipant(model, targets[0].Trim());
                    var last = EnsureParticipant(model, targets[targets.Length - 1].Trim());
                    model.Events.Add(new SequenceEvent { Kind = SequenceEventKind.Note, From = first, To = last, Text = Clean(note.Groups[2].Value) });
                    continue;
                }

                var message = MessagePattern.Match(line);
                if (message.Success)
                {
                    var arrow = message.Groups[2].Value;
                    model.Events.Add(new SequenceEvent
                    {
                        Kind = SequenceEventKind.Message,
                        From = EnsureParticipant(model, message.Groups[1].Value),
                        To = EnsureParticipant(model, message.Groups[3].Value),
                        Text = Clean(message.Groups[4].Value),
                        Dashed = arrow.StartsWith("--", StringComparison.Ordinal),
                        Head = arrow.EndsWith("x", StringComparison.Ordinal) ? ArrowHead.Cross
                            : arrow.EndsWith(">>", StringComparison.Ordinal) ? ArrowHead.Filled : ArrowHead.Open
                    });
                    continue;
                }

                var blockStart = BlockStartPattern.Match(line);
                if (blockStart.Success)
                {
                    model.Events.Add(new SequenceEvent
                    {
                        Kind = SequenceEventKind.BlockStart,
                        Text = blockStart.Groups[1].Value + (blockStart.Groups[2].Length > 0 ? " [" + Clean(blockStart.Groups[2].Value) + "]" : string.Empty)
                    });
                    continue;
                }

                var blockElse = BlockElsePattern.Match(line);
                if (blockElse.Success)
                {
                    model.Events.Add(new SequenceEvent { Kind = SequenceEventKind.BlockElse, Text = Clean(blockElse.Groups[1].Value + " " + blockElse.Groups[2].Value) });
                    continue;
                }

                if (line.Equals("end", StringComparison.OrdinalIgnoreCase))
                {
                    model.Events.Add(new SequenceEvent { Kind = SequenceEventKind.BlockEnd });
                }
            }
        }

        private static void ParseFlowchart(MermaidDiagramModel model, List<string> lines)
        {
            foreach (var rawLine in lines)
            {
                foreach (var statement in rawLine.Split(';'))
                {
                    ParseFlowStatement(model, statement);
                }
            }

            AssignLayers(model);
        }

        private static void ParseFlowStatement(MermaidDiagramModel model, string statement)
        {
            var text = statement.Trim();
            if (text.Length == 0 || StartsWithKeyword(text, "subgraph") || StartsWithKeyword(text, "end") || StartsWithKeyword(text, "classDef")
                || StartsWithKeyword(text, "class") || StartsWithKeyword(text, "style") || StartsWithKeyword(text, "click")
                || StartsWithKeyword(text, "linkStyle") || StartsWithKeyword(text, "direction"))
            {
                return;
            }

            var position = 0;
            var previous = -1;
            FlowEdge pending = null;
            while (position < text.Length)
            {
                var node = FlowNodePattern.Match(text, position);
                if (!node.Success)
                {
                    return;
                }

                var current = EnsureNode(model, node);
                position = node.Index + node.Length;
                if (previous >= 0 && pending != null)
                {
                    pending.From = previous;
                    pending.To = current;
                    model.Edges.Add(pending);
                    pending = null;
                }

                previous = current;
                var edge = FlowEdgePattern.Match(text, position);
                if (!edge.Success)
                {
                    return;
                }

                position = edge.Index + edge.Length;
                var arrow = edge.Groups["arrow"].Value;
                pending = new FlowEdge
                {
                    Text = Clean(edge.Groups["t1"].Success ? edge.Groups["t1"].Value : edge.Groups["t2"].Value),
                    Dashed = arrow.Contains("."),
                    Head = arrow == "---" || arrow == "-.-" ? ArrowHead.None
                        : arrow == "--x" ? ArrowHead.Cross : arrow == "--o" ? ArrowHead.Open : ArrowHead.Filled
                };
            }

        }

        private static int EnsureNode(MermaidDiagramModel model, Match match)
        {
            var id = match.Groups["id"].Value;
            var index = model.Nodes.FindIndex(n => n.Id == id);
            if (index < 0)
            {
                model.Nodes.Add(new FlowNode(id) { Order = model.Nodes.Count });
                index = model.Nodes.Count - 1;
            }

            var node = model.Nodes[index];
            foreach (var group in new[] { "l1", "l2", "l3" })
            {
                if (match.Groups[group].Success)
                {
                    node.Label = Clean(match.Groups[group].Value.Trim('[', ']', '(', ')', '{', '}'));
                    node.IsDecision = group == "l3";
                }
            }

            return index;
        }

        private static void AssignLayers(MermaidDiagramModel model)
        {
            var count = model.Nodes.Count;
            for (var pass = 0; pass < count; pass++)
            {
                var changed = false;
                foreach (var edge in model.Edges)
                {
                    if (edge.From == edge.To)
                    {
                        continue;
                    }

                    var wanted = model.Nodes[edge.From].Layer + 1;
                    if (model.Nodes[edge.To].Layer < wanted && wanted < count)
                    {
                        model.Nodes[edge.To].Layer = wanted;
                        changed = true;
                    }
                }

                if (!changed)
                {
                    break;
                }
            }
        }

        private static bool StartsWithKeyword(string text, string keyword)
        {
            return text.StartsWith(keyword, StringComparison.Ordinal)
                && (text.Length == keyword.Length || char.IsWhiteSpace(text[keyword.Length]));
        }

        private static int FindParticipant(MermaidDiagramModel model, string id)
        {
            return model.Participants.FindIndex(p => p.Id == id);
        }

        private static int EnsureParticipant(MermaidDiagramModel model, string id)
        {
            var index = FindParticipant(model, id);
            if (index >= 0)
            {
                return index;
            }

            model.Participants.Add(new SequenceParticipant(id, id));
            return model.Participants.Count - 1;
        }

        private static string Clean(string text)
        {
            return Regex.Replace(text ?? string.Empty, @"<br\s*/?>", " ", RegexOptions.IgnoreCase).Trim().Trim('"');
        }
    }
}
