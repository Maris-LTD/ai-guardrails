using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Maris.AIGuardrails.Editor.UI
{
    public sealed class MermaidDiagramRenderer
    {
        private const float Margin = 20f;
        private const float HeaderHeight = 30f;
        private const float NodeWidth = 170f;
        private const float NodeHeight = 46f;
        private const float LayerGap = 60f;
        private const float NodeGap = 26f;

        private sealed class BlockFrame
        {
            public float Top;
            public float Bottom;
            public string Title;
            public int Depth;
        }

        private string source;
        private MermaidDiagramModel model = new MermaidDiagramModel();
        private Vector2 contentSize;
        private float columnWidth;
        private float[] eventY = new float[0];
        private string[] participantFiles = new string[0];
        private readonly List<BlockFrame> frames = new List<BlockFrame>();
        private Rect[] nodeRects = new Rect[0];
        private GUIStyle labelStyle;
        private GUIStyle boxStyle;

        public Func<string, string> ParticipantFileResolver { get; set; }
        public Action<string> OpenFile { get; set; }

        public void SetSource(string text)
        {
            if (string.Equals(source, text, StringComparison.Ordinal))
            {
                return;
            }

            source = text;
            model = MermaidParser.Parse(text);
            frames.Clear();
            contentSize = Vector2.zero;
            if (model.Kind == MermaidDiagramKind.Sequence)
            {
                LayoutSequence();
            }
            else if (model.Kind == MermaidDiagramKind.Flowchart)
            {
                LayoutFlowchart();
            }
        }

        public void DrawScrollable(ref Vector2 scroll, float maxHeight)
        {
            if (model.Kind == MermaidDiagramKind.None || (model.Kind == MermaidDiagramKind.Sequence && model.Participants.Count == 0)
                || (model.Kind == MermaidDiagramKind.Flowchart && model.Nodes.Count == 0))
            {
                EditorGUILayout.HelpBox("No diagram content.", MessageType.None);
                return;
            }

            if (model.Kind == MermaidDiagramKind.Unsupported)
            {
                EditorGUILayout.HelpBox(model.UnsupportedReason, MessageType.Info);
                return;
            }

            EnsureStyles();
            scroll = GUILayout.BeginScrollView(scroll, true, true, GUILayout.Height(Mathf.Min(maxHeight, contentSize.y + 24f)));
            var area = GUILayoutUtility.GetRect(contentSize.x, contentSize.y);
            if (model.Kind == MermaidDiagramKind.Sequence)
            {
                DrawSequence(area.position);
            }
            else
            {
                DrawFlowchart(area.position);
            }

            GUILayout.EndScrollView();
        }

        private void EnsureStyles()
        {
            if (labelStyle != null)
            {
                return;
            }

            labelStyle = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow, wordWrap = false };
            boxStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, wordWrap = true, fontSize = 10, clipping = TextClipping.Clip };
        }

        private void LayoutSequence()
        {
            var longest = 0;
            foreach (var item in model.Events)
            {
                longest = Math.Max(longest, item.Text.Length);
            }

            columnWidth = Mathf.Clamp(longest * 6.2f, 170f, 300f);
            var width = Margin * 2f + columnWidth * model.Participants.Count;
            participantFiles = new string[model.Participants.Count];
            for (var i = 0; i < participantFiles.Length; i++)
            {
                var participant = model.Participants[i];
                participantFiles[i] = ParticipantFileResolver?.Invoke(participant.Label) ?? ParticipantFileResolver?.Invoke(participant.Id);
            }

            eventY = new float[model.Events.Count];
            var open = new Stack<KeyValuePair<float, string>>();
            var y = Margin + HeaderHeight + 18f;
            for (var i = 0; i < model.Events.Count; i++)
            {
                var item = model.Events[i];
                switch (item.Kind)
                {
                    case SequenceEventKind.Message:
                        var self = item.From == item.To;
                        eventY[i] = y + (self ? 16f : 24f);
                        y += self ? 46f : 38f;
                        break;
                    case SequenceEventKind.Note:
                        eventY[i] = y + 2f;
                        y += 34f;
                        break;
                    case SequenceEventKind.BlockStart:
                        eventY[i] = y;
                        open.Push(new KeyValuePair<float, string>(y, item.Text));
                        y += 26f;
                        break;
                    case SequenceEventKind.BlockElse:
                        eventY[i] = y + 4f;
                        y += 24f;
                        break;
                    default:
                        eventY[i] = y;
                        CloseFrame(open, y);
                        y += 12f;
                        break;
                }
            }

            while (open.Count > 0)
            {
                CloseFrame(open, y);
            }

            contentSize = new Vector2(width, y + Margin);
        }

        private void CloseFrame(Stack<KeyValuePair<float, string>> open, float bottom)
        {
            if (open.Count == 0)
            {
                return;
            }

            var start = open.Pop();
            frames.Add(new BlockFrame { Top = start.Key, Bottom = bottom + 2f, Title = start.Value, Depth = open.Count });
        }

        private float ColumnCenter(int index)
        {
            return Margin + columnWidth * index + columnWidth * 0.5f;
        }

        private void DrawSequence(Vector2 origin)
        {
            var repaint = Event.current.type == EventType.Repaint;
            var totalWidth = contentSize.x;
            var bottom = contentSize.y - Margin;
            if (repaint)
            {
                foreach (var frame in frames)
                {
                    var inset = 8f + frame.Depth * 6f;
                    MermaidDrawing.Frame(new Rect(origin.x + inset, origin.y + frame.Top, totalWidth - inset * 2f, frame.Bottom - frame.Top), MermaidDrawing.FaintColor);
                }

                for (var i = 0; i < model.Participants.Count; i++)
                {
                    var x = origin.x + ColumnCenter(i);
                    Handles.color = MermaidDrawing.FaintColor;
                    Handles.DrawDottedLine(new Vector3(x, origin.y + Margin + HeaderHeight), new Vector3(x, origin.y + bottom), 4f);
                }
            }

            for (var i = 0; i < model.Events.Count; i++)
            {
                DrawSequenceEvent(model.Events[i], eventY[i], origin, repaint);
            }

            for (var i = 0; i < model.Participants.Count; i++)
            {
                DrawParticipant(i, origin);
            }
        }

        private void DrawParticipant(int index, Vector2 origin)
        {
            var width = columnWidth - 24f;
            var rect = new Rect(origin.x + ColumnCenter(index) - width * 0.5f, origin.y + Margin, width, HeaderHeight);
            var participant = model.Participants[index];
            var file = participantFiles[index];
            var previous = GUI.backgroundColor;
            if (file == null)
            {
                GUI.backgroundColor = MermaidDrawing.NodeColor;
                GUI.Box(rect, new GUIContent(participant.Label, participant.Label), boxStyle);
            }
            else
            {
                GUI.backgroundColor = MermaidDrawing.LinkColor;
                if (GUI.Button(rect, new GUIContent(participant.Label, "Open " + file), EditorStyles.miniButton))
                {
                    OpenFile?.Invoke(file);
                }
            }

            GUI.backgroundColor = previous;
        }

        private void DrawSequenceEvent(SequenceEvent item, float y, Vector2 origin, bool repaint)
        {
            switch (item.Kind)
            {
                case SequenceEventKind.Message:
                    DrawMessage(item, y, origin, repaint);
                    break;
                case SequenceEventKind.Note:
                    var left = Mathf.Min(ColumnCenter(item.From), ColumnCenter(item.To)) - 70f;
                    var right = Mathf.Max(ColumnCenter(item.From), ColumnCenter(item.To)) + 70f;
                    var previous = GUI.backgroundColor;
                    GUI.backgroundColor = MermaidDrawing.NoteColor;
                    GUI.Box(new Rect(origin.x + left, origin.y + y, right - left, 28f), new GUIContent(item.Text, item.Text), boxStyle);
                    GUI.backgroundColor = previous;
                    break;
                case SequenceEventKind.BlockStart:
                    GUI.Label(new Rect(origin.x + 14f, origin.y + y + 2f, 280f, 18f), item.Text, EditorStyles.miniBoldLabel);
                    break;
                case SequenceEventKind.BlockElse:
                    if (repaint)
                    {
                        MermaidDrawing.Line(new Vector2(origin.x + 8f, origin.y + y), new Vector2(origin.x + contentSize.x - 8f, origin.y + y), true);
                    }

                    GUI.Label(new Rect(origin.x + 14f, origin.y + y, 280f, 18f), "[" + item.Text + "]", EditorStyles.miniLabel);
                    break;
            }
        }

        private void DrawMessage(SequenceEvent item, float y, Vector2 origin, bool repaint)
        {
            var x1 = origin.x + ColumnCenter(item.From);
            var x2 = origin.x + ColumnCenter(item.To);
            var top = origin.y + y;
            if (item.From == item.To)
            {
                if (repaint)
                {
                    var loop = new[] { new Vector2(x1, top - 8f), new Vector2(x1 + 36f, top - 8f), new Vector2(x1 + 36f, top + 8f), new Vector2(x1, top + 8f) };
                    MermaidDrawing.Polyline(loop, item.Dashed);
                    MermaidDrawing.Arrow(loop[3], Vector2.left, item.Head);
                }

                GUI.Label(new Rect(x1 + 40f, top - 10f, 240f, 18f), item.Text, EditorStyles.miniLabel);
                return;
            }

            if (repaint)
            {
                var direction = x2 > x1 ? Vector2.right : Vector2.left;
                MermaidDrawing.Line(new Vector2(x1, top), new Vector2(x2, top), item.Dashed);
                MermaidDrawing.Arrow(new Vector2(x2, top), direction, item.Head);
            }

            var span = Mathf.Max(Mathf.Abs(x2 - x1), Mathf.Min(300f, item.Text.Length * 6.2f));
            GUI.Label(new Rect((x1 + x2) * 0.5f - span * 0.5f, top - 20f, span, 18f), item.Text, labelStyle);
        }

        private void LayoutFlowchart()
        {
            var layerCount = 0;
            foreach (var node in model.Nodes)
            {
                layerCount = Math.Max(layerCount, node.Layer + 1);
            }

            var layers = new List<FlowNode>[layerCount];
            for (var i = 0; i < layerCount; i++)
            {
                layers[i] = new List<FlowNode>();
            }

            foreach (var node in model.Nodes)
            {
                layers[node.Layer].Add(node);
            }

            var widest = 0;
            foreach (var layer in layers)
            {
                widest = Math.Max(widest, layer.Count);
            }

            var horizontal = model.HorizontalFlow;
            var crossSize = widest * (horizontal ? NodeHeight : NodeWidth) + (widest - 1) * NodeGap;
            nodeRects = new Rect[model.Nodes.Count];
            for (var layerIndex = 0; layerIndex < layerCount; layerIndex++)
            {
                var layer = layers[layerIndex];
                var layerCross = layer.Count * (horizontal ? NodeHeight : NodeWidth) + (layer.Count - 1) * NodeGap;
                var cross = Margin + (crossSize - layerCross) * 0.5f;
                var main = Margin + layerIndex * ((horizontal ? NodeWidth : NodeHeight) + LayerGap);
                foreach (var node in layer)
                {
                    var rect = horizontal ? new Rect(main, cross, NodeWidth, NodeHeight) : new Rect(cross, main, NodeWidth, NodeHeight);
                    nodeRects[model.Nodes.IndexOf(node)] = rect;
                    cross += (horizontal ? NodeHeight : NodeWidth) + NodeGap;
                }
            }

            var mainSize = layerCount * (horizontal ? NodeWidth : NodeHeight) + (layerCount - 1) * LayerGap;
            contentSize = horizontal
                ? new Vector2(mainSize + Margin * 2f + 40f, crossSize + Margin * 2f)
                : new Vector2(crossSize + Margin * 2f + 40f, mainSize + Margin * 2f);
        }

        private void DrawFlowchart(Vector2 origin)
        {
            var repaint = Event.current.type == EventType.Repaint;
            if (repaint)
            {
                foreach (var edge in model.Edges)
                {
                    DrawEdge(edge, origin);
                }
            }

            var previous = GUI.backgroundColor;
            for (var i = 0; i < model.Nodes.Count; i++)
            {
                var rect = nodeRects[i];
                rect.position += origin;
                GUI.backgroundColor = model.Nodes[i].IsDecision ? MermaidDrawing.DecisionColor : MermaidDrawing.NodeColor;
                GUI.Box(rect, new GUIContent(model.Nodes[i].Label, model.Nodes[i].Label), boxStyle);
            }

            GUI.backgroundColor = previous;
            foreach (var edge in model.Edges)
            {
                if (edge.Text.Length > 0)
                {
                    var points = EdgePoints(edge, origin);
                    var middle = (points[0] + points[points.Length - 1]) * 0.5f;
                    GUI.Label(new Rect(middle.x - 70f, middle.y - 9f, 140f, 18f), edge.Text, labelStyle);
                }
            }
        }

        private void DrawEdge(FlowEdge edge, Vector2 origin)
        {
            var points = EdgePoints(edge, origin);
            MermaidDrawing.Polyline(points, edge.Dashed);
            MermaidDrawing.Arrow(points[points.Length - 1], points[points.Length - 1] - points[points.Length - 2], edge.Head);
        }

        private Vector2[] EdgePoints(FlowEdge edge, Vector2 origin)
        {
            var from = nodeRects[edge.From];
            var to = nodeRects[edge.To];
            from.position += origin;
            to.position += origin;
            var horizontal = model.HorizontalFlow;
            var forward = model.Nodes[edge.To].Layer > model.Nodes[edge.From].Layer;
            if (forward)
            {
                return horizontal
                    ? new[] { new Vector2(from.xMax, from.center.y), new Vector2(to.xMin, to.center.y) }
                    : new[] { new Vector2(from.center.x, from.yMax), new Vector2(to.center.x, to.yMin) };
            }

            if (edge.From == edge.To)
            {
                return new[]
                {
                    new Vector2(from.xMax, from.center.y - 8f), new Vector2(from.xMax + 26f, from.center.y - 8f),
                    new Vector2(from.xMax + 26f, from.center.y + 8f), new Vector2(from.xMax, from.center.y + 8f)
                };
            }

            if (model.Nodes[edge.To].Layer == model.Nodes[edge.From].Layer)
            {
                if (horizontal)
                {
                    return to.center.y >= from.center.y
                        ? new[] { new Vector2(from.center.x, from.yMax), new Vector2(to.center.x, to.yMin) }
                        : new[] { new Vector2(from.center.x, from.yMin), new Vector2(to.center.x, to.yMax) };
                }

                return to.center.x >= from.center.x
                    ? new[] { new Vector2(from.xMax, from.center.y), new Vector2(to.xMin, to.center.y) }
                    : new[] { new Vector2(from.xMin, from.center.y), new Vector2(to.xMax, to.center.y) };
            }

            var detour = Mathf.Max(from.xMax, to.xMax) + 36f;
            return new[]
            {
                new Vector2(from.xMax, from.center.y), new Vector2(detour, from.center.y),
                new Vector2(detour, to.center.y), new Vector2(to.xMax, to.center.y)
            };
        }
    }
}
