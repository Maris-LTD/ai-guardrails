using UnityEditor;
using UnityEngine;

namespace Maris.AIGuardrails.Editor.UI
{
    internal static class MermaidDrawing
    {
        public static Color LineColor => EditorGUIUtility.isProSkin ? new Color(0.78f, 0.78f, 0.78f) : new Color(0.25f, 0.25f, 0.25f);
        public static Color FaintColor => EditorGUIUtility.isProSkin ? new Color(0.55f, 0.55f, 0.55f) : new Color(0.5f, 0.5f, 0.5f);
        public static Color NodeColor => EditorGUIUtility.isProSkin ? new Color(0.30f, 0.42f, 0.60f) : new Color(0.70f, 0.82f, 0.98f);
        public static Color DecisionColor => EditorGUIUtility.isProSkin ? new Color(0.62f, 0.48f, 0.22f) : new Color(0.98f, 0.88f, 0.60f);
        public static Color LinkColor => EditorGUIUtility.isProSkin ? new Color(0.35f, 0.65f, 1f) : new Color(0.55f, 0.75f, 1f);
        public static Color NoteColor => EditorGUIUtility.isProSkin ? new Color(0.55f, 0.50f, 0.25f) : new Color(1f, 0.96f, 0.70f);

        public static void Line(Vector2 from, Vector2 to, bool dashed)
        {
            Handles.color = LineColor;
            if (dashed)
            {
                Handles.DrawDottedLine(from, to, 4f);
            }
            else
            {
                Handles.DrawAAPolyLine(2f, from, to);
            }
        }

        public static void Polyline(Vector2[] points, bool dashed)
        {
            for (var i = 0; i < points.Length - 1; i++)
            {
                Line(points[i], points[i + 1], dashed);
            }
        }

        public static void Frame(Rect rect, Color color)
        {
            Handles.color = color;
            Handles.DrawAAPolyLine(1.5f,
                new Vector3(rect.xMin, rect.yMin), new Vector3(rect.xMax, rect.yMin),
                new Vector3(rect.xMax, rect.yMax), new Vector3(rect.xMin, rect.yMax), new Vector3(rect.xMin, rect.yMin));
        }

        public static void Arrow(Vector2 tip, Vector2 direction, ArrowHead head)
        {
            if (head == ArrowHead.None || direction.sqrMagnitude < 0.0001f)
            {
                return;
            }

            var forward = direction.normalized;
            var side = new Vector2(-forward.y, forward.x);
            var back = tip - forward * 9f;
            Handles.color = LineColor;
            switch (head)
            {
                case ArrowHead.Filled:
                    Handles.DrawAAConvexPolygon(tip, back + side * 4.5f, back - side * 4.5f);
                    break;
                case ArrowHead.Open:
                    Handles.DrawAAPolyLine(2f, back + side * 4.5f, tip, back - side * 4.5f);
                    break;
                default:
                    Handles.DrawAAPolyLine(2f, tip + side * 4f + forward * 4f, tip - side * 4f - forward * 4f);
                    Handles.DrawAAPolyLine(2f, tip - side * 4f + forward * 4f, tip + side * 4f - forward * 4f);
                    break;
            }
        }
    }
}
