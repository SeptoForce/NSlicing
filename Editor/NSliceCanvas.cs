using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UIElements;

namespace SeptoForce.NSlicing.Editor
{
    internal sealed class NSliceCanvas : VisualElement
    {
        private readonly NSliceMeshBuilder builder = new NSliceMeshBuilder();
        private readonly VertexHelper helper = new VertexHelper();
        private readonly List<Vector3> positions = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<int> indices = new List<int>();
        private Mesh mesh;
        private NSliceDefinition data;
        private Vector2 previewSize = new Vector2(480, 240);
        private Rect imageRect;
        private bool sourceView;
        private int selectedColumn;
        private int selectedRow;
        private bool highlightedColumns;
        private int highlightedCut = -1;

        public Action<int, int> SelectCell;
        public Action<bool, int, float> MoveCut;
        public NSliceCanvas(bool sourceView)
        {
            this.sourceView = sourceView;
            AddToClassList("ns-canvas");
            generateVisualContent += Draw;
            if (sourceView)
                this.AddManipulator(new CutManipulator(this));
            RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                if (mesh)
                    UnityEngine.Object.DestroyImmediate(mesh);
                mesh = null;
                helper.Dispose();
            });
        }

        public void SetData(NSliceDefinition value, Vector2 size, int column, int row)
        {
            data = value;
            previewSize = size;
            selectedColumn = column;
            selectedRow = row;
            MarkDirtyRepaint();
        }

        public void HighlightCut(bool columns, int index)
        {
            highlightedColumns = columns;
            highlightedCut = index;
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            if (!data || data.GetProblem() != null || contentRect.width <= 24 || contentRect.height <= 24)
                return;
            var size = sourceView ? data.Sprite.rect.size : previewSize;
            var scale = Mathf.Min((contentRect.width - 24) / size.x, (contentRect.height - 24) / size.y);
            imageRect = new Rect(contentRect.center - size * scale * 0.5f, size * scale);
            if (!mesh)
                mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave, name = "N-Slice editor preview" };
            builder.Build(helper, data, new Rect(Vector2.zero, size), 1, Color.white);
            helper.FillMesh(mesh);
            mesh.GetVertices(positions);
            mesh.GetUVs(0, uvs);
            mesh.GetTriangles(indices, 0);
            if (positions.Count > 0)
            {
                var output = context.Allocate(positions.Count, indices.Count, data.Sprite.texture);
                var region = output.uvRegion;
                for (var i = 0; i < positions.Count; i++)
                    output.SetNextVertex(new Vertex
                    {
                        position = new Vector3(imageRect.x + positions[i].x * scale,
                            imageRect.yMax - positions[i].y * scale, Vertex.nearZ),
                        tint = Color.white,
                        uv = new Vector2(region.x + uvs[i].x * region.width, region.y + uvs[i].y * region.height)
                    });
                for (var i = 0; i < indices.Count; i += 3)
                {
                    output.SetNextIndex((ushort)indices[i]);
                    output.SetNextIndex((ushort)indices[i + 1]);
                    output.SetNextIndex((ushort)indices[i + 2]);
                }
            }
            if (sourceView)
                DrawGrid(context.painter2D);
        }

        public string GetStatistics()
        {
            if (!data)
                return "Choose a definition to begin.";
            var problem = data.GetProblem();
            if (problem != null)
                return problem;
            builder.Build(helper, data, new Rect(Vector2.zero, previewSize), 1, Color.white);
            if (builder.GridExceedsBudget)
                return "The grid exceeds the preview's 4096-quad budget.";
            var text = $"{data.Horizontal.Count} columns × {data.Vertical.Count} rows · {builder.QuadCount} quads · {builder.VertexCount} vertices";
            return builder.TileScale > 1.0001f ? text + $"\nTile size increased ×{builder.TileScale:0.##} to fit the mesh budget." : text;
        }

        private void DrawGrid(Painter2D painter)
        {
            for (var row = 0; row < data.Vertical.Count; row++)
                for (var column = 0; column < data.Horizontal.Count; column++)
                {
                    var x = data.Horizontal;
                    var y = data.Vertical;
                    var rect = new Rect(imageRect.x + x.Start(column) * imageRect.width,
                        imageRect.yMax - y[row].End * imageRect.height,
                        (x[column].End - x.Start(column)) * imageRect.width,
                        (y[row].End - y.Start(row)) * imageRect.height);
                    var tiled = x[column].Mode == SliceMode.Tile || y[row].Mode == SliceMode.Tile;
                    var fixedCell = x[column].Mode == SliceMode.Fixed && y[row].Mode == SliceMode.Fixed;
                    painter.fillColor = tiled ? new Color(1, 0.65f, 0.2f, 0.15f) :
                        fixedCell ? new Color(0.3f, 0.9f, 0.55f, 0.15f) : new Color(0.25f, 0.65f, 1, 0.12f);
                    Trace(painter, rect);
                    painter.Fill();
                    painter.strokeColor = new Color(1, 1, 1, 0.35f);
                    painter.lineWidth = 1;
                    Trace(painter, rect);
                    painter.Stroke();
                }
            var horizontal = data.Horizontal;
            var vertical = data.Vertical;
            var columnRect = new Rect(imageRect.x + horizontal.Start(selectedColumn) * imageRect.width, imageRect.y,
                (horizontal[selectedColumn].End - horizontal.Start(selectedColumn)) * imageRect.width, imageRect.height);
            var rowRect = new Rect(imageRect.x, imageRect.yMax - vertical[selectedRow].End * imageRect.height,
                imageRect.width, (vertical[selectedRow].End - vertical.Start(selectedRow)) * imageRect.height);
            Highlight(painter, columnRect, new Color(0.3f, 0.85f, 1));
            Highlight(painter, rowRect, new Color(1, 0.55f, 0.8f));
            painter.strokeColor = Color.white;
            painter.lineWidth = 3;
            Trace(painter, new Rect(columnRect.x, rowRect.y, columnRect.width, rowRect.height));
            painter.Stroke();
            var axis = highlightedColumns ? horizontal : vertical;
            if (highlightedCut < 0 || highlightedCut >= axis.Count - 1)
                return;
            painter.strokeColor = new Color(1, 0.9f, 0.2f);
            painter.lineWidth = 3;
            painter.BeginPath();
            if (highlightedColumns)
            {
                var position = imageRect.x + axis[highlightedCut].End * imageRect.width;
                painter.MoveTo(new Vector2(position, imageRect.yMin));
                painter.LineTo(new Vector2(position, imageRect.yMax));
            }
            else
            {
                var position = imageRect.yMax - axis[highlightedCut].End * imageRect.height;
                painter.MoveTo(new Vector2(imageRect.xMin, position));
                painter.LineTo(new Vector2(imageRect.xMax, position));
            }
            painter.Stroke();
        }

        private static void Highlight(Painter2D painter, Rect rect, Color color)
        {
            painter.fillColor = new Color(color.r, color.g, color.b, 0.12f);
            painter.strokeColor = color;
            painter.lineWidth = 2;
            Trace(painter, rect);
            painter.Fill();
            painter.Stroke();
        }

        private static void Trace(Painter2D painter, Rect rect)
        {
            painter.BeginPath();
            painter.MoveTo(new Vector2(rect.xMin, rect.yMin));
            painter.LineTo(new Vector2(rect.xMax, rect.yMin));
            painter.LineTo(new Vector2(rect.xMax, rect.yMax));
            painter.LineTo(new Vector2(rect.xMin, rect.yMax));
            painter.ClosePath();
        }

        private sealed class CutManipulator : PointerManipulator
        {
            private readonly NSliceCanvas canvas;
            private int cut = -1;
            private bool columns;
            private int undoGroup;

            public CutManipulator(NSliceCanvas canvas) => this.canvas = canvas;

            protected override void RegisterCallbacksOnTarget()
            {
                target.RegisterCallback<PointerDownEvent>(Down);
                target.RegisterCallback<PointerMoveEvent>(Move);
                target.RegisterCallback<PointerUpEvent>(Up);
                target.RegisterCallback<PointerCaptureOutEvent>(CaptureOut);
            }

            protected override void UnregisterCallbacksFromTarget()
            {
                target.UnregisterCallback<PointerDownEvent>(Down);
                target.UnregisterCallback<PointerMoveEvent>(Move);
                target.UnregisterCallback<PointerUpEvent>(Up);
                target.UnregisterCallback<PointerCaptureOutEvent>(CaptureOut);
            }

            private void Down(PointerDownEvent evt)
            {
                if (evt.button != 0 || !canvas.data || !canvas.imageRect.Contains(evt.localPosition))
                    return;
                var position = (Vector2)evt.localPosition;
                var rect = canvas.imageRect;
                for (var i = 0; i < canvas.data.Horizontal.Count - 1; i++)
                    if (Mathf.Abs(position.x - (rect.x + canvas.data.Horizontal[i].End * rect.width)) <= 5)
                    {
                        cut = i;
                        columns = true;
                        break;
                    }
                if (cut < 0)
                    for (var i = 0; i < canvas.data.Vertical.Count - 1; i++)
                        if (Mathf.Abs(position.y - (rect.yMax - canvas.data.Vertical[i].End * rect.height)) <= 5)
                        {
                            cut = i;
                            columns = false;
                            break;
                        }
                if (cut >= 0)
                {
                    canvas.HighlightCut(columns, cut);
                    Undo.IncrementCurrentGroup();
                    undoGroup = Undo.GetCurrentGroup();
                    target.CapturePointer(evt.pointerId);
                }
                else
                {
                    var u = Mathf.Clamp01((position.x - rect.x) / rect.width);
                    var v = Mathf.Clamp01((rect.yMax - position.y) / rect.height);
                    var column = 0;
                    var row = 0;
                    while (column < canvas.data.Horizontal.Count - 1 && u > canvas.data.Horizontal[column].End)
                        column++;
                    while (row < canvas.data.Vertical.Count - 1 && v > canvas.data.Vertical[row].End)
                        row++;
                    canvas.SelectCell?.Invoke(column, row);
                }
                evt.StopPropagation();
            }

            private void Move(PointerMoveEvent evt)
            {
                if (cut < 0 || !target.HasPointerCapture(evt.pointerId))
                    return;
                var rect = canvas.imageRect;
                var value = columns ? (evt.localPosition.x - rect.x) / rect.width : (rect.yMax - evt.localPosition.y) / rect.height;
                canvas.MoveCut?.Invoke(columns, cut, value);
                evt.StopPropagation();
            }

            private void Up(PointerUpEvent evt)
            {
                if (cut < 0 || !target.HasPointerCapture(evt.pointerId))
                    return;
                Undo.CollapseUndoOperations(undoGroup);
                cut = -1;
                target.ReleasePointer(evt.pointerId);
                evt.StopPropagation();
            }

            private void CaptureOut(PointerCaptureOutEvent evt)
            {
                if (cut >= 0)
                    Undo.CollapseUndoOperations(undoGroup);
                cut = -1;
            }
        }
    }
}
