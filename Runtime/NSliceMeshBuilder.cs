using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;
using UnityEngine.Scripting.APIUpdating;

namespace SeptoForce.NSlicing
{
    [MovedFrom(true, sourceNamespace: "Franko.NSlicing", sourceAssembly: "Franko.NSlicing")]
    public sealed class NSliceMeshBuilder
    {
        public const int AbsoluteQuadLimit = 16000;
        public const int DefaultQuadLimit = 4096;

        private readonly List<Vector2> xPoints = new List<Vector2>(32);
        private readonly List<Vector2> yPoints = new List<Vector2>(32);
        private readonly List<Vector2Int> xEdges = new List<Vector2Int>(32);
        private readonly List<Vector2Int> yEdges = new List<Vector2Int>(32);

        public int QuadCount { get; private set; }
        public int VertexCount { get; private set; }
        public float TileScale { get; private set; } = 1;
        public bool GridExceedsBudget { get; private set; }

        public void Build(VertexHelper mesh, NSliceDefinition data, Rect rect, float pixelsPerUnit, Color32 color,
            int quadLimit = DefaultQuadLimit)
            => Build(mesh, data, data ? data.Sprite : null, rect, pixelsPerUnit, color, quadLimit);

        public void Build(VertexHelper mesh, NSliceDefinition data, Sprite source, Rect rect, float pixelsPerUnit,
            Color32 color, int quadLimit = DefaultQuadLimit)
        {
            mesh.Clear();
            QuadCount = VertexCount = 0;
            TileScale = 1;
            GridExceedsBudget = false;
            if (!data || data.GetProblem(source) != null || !Finite(rect.x) || !Finite(rect.y) ||
                !Finite(rect.width) || !Finite(rect.height) || rect.width <= 0 || rect.height <= 0 ||
                !Finite(pixelsPerUnit) || pixelsPerUnit <= 0)
                return;

            quadLimit = Mathf.Clamp(quadLimit, 1, AbsoluteQuadLimit);
            var x = data.Horizontal;
            var y = data.Vertical;
            var size = source.rect.size / pixelsPerUnit;
            if ((long)x.Count * y.Count > quadLimit)
            {
                GridExceedsBudget = true;
                return;
            }

            var low = 1f;
            var high = 1f;
            while (Count(x, size.x, rect.width, high, quadLimit) * Count(y, size.y, rect.height, high, quadLimit) > quadLimit)
                high *= 2;
            if (high > 1)
            {
                for (var i = 0; i < 24; i++)
                {
                    var mid = (low + high) * 0.5f;
                    if (Count(x, size.x, rect.width, mid, quadLimit) * Count(y, size.y, rect.height, mid, quadLimit) > quadLimit)
                        low = mid;
                    else
                        high = mid;
                }
                TileScale = high;
            }

            var padding = DataUtility.GetPadding(source);
            var sourceSize = source.rect.size;
            var uv = DataUtility.GetOuterUV(source);
            BuildAxis(x, size.x, rect.width, rect.x, TileScale, padding.x / sourceSize.x,
                1 - padding.z / sourceSize.x, xPoints, xEdges);
            BuildAxis(y, size.y, rect.height, rect.y, TileScale, padding.y / sourceSize.y,
                1 - padding.w / sourceSize.y, yPoints, yEdges);

            var left = padding.x / sourceSize.x;
            var bottom = padding.y / sourceSize.y;
            var visibleWidth = 1 - (padding.x + padding.z) / sourceSize.x;
            var visibleHeight = 1 - (padding.y + padding.w) / sourceSize.y;
            if (visibleWidth <= 0 || visibleHeight <= 0)
                return;
            for (var row = 0; row < yPoints.Count; row++)
            {
                var yp = yPoints[row];
                for (var column = 0; column < xPoints.Count; column++)
                {
                    var xp = xPoints[column];
                    mesh.AddVert(new Vector3(xp.x, yp.x), color,
                        new Vector2(Mathf.Lerp(uv.x, uv.z, (xp.y - left) / visibleWidth),
                            Mathf.Lerp(uv.y, uv.w, (yp.y - bottom) / visibleHeight)));
                }
            }
            for (var row = 0; row < yEdges.Count; row++)
                for (var column = 0; column < xEdges.Count; column++)
                {
                    var xe = xEdges[column];
                    var ye = yEdges[row];
                    var a = ye.x * xPoints.Count + xe.x;
                    var b = ye.y * xPoints.Count + xe.x;
                    var c = ye.y * xPoints.Count + xe.y;
                    var d = ye.x * xPoints.Count + xe.y;
                    mesh.AddTriangle(a, b, c);
                    mesh.AddTriangle(c, d, a);
                }
            QuadCount = xEdges.Count * yEdges.Count;
            VertexCount = mesh.currentVertCount;
        }

        public static float MapPosition(SliceAxis axis, float sourceLength, float targetLength, float position, float tileScale = 1)
        {
            var offset = 0f;
            var fixedFraction = axis.FixedFraction;
            for (var i = 0; i < axis.Count; i++)
            {
                var length = axis.BandLength(i, sourceLength, targetLength, fixedFraction);
                if (length > 0 && position <= offset + length)
                {
                    var start = axis.Start(i);
                    var fraction = axis[i].End - start;
                    var local = Mathf.Clamp(position - offset, 0, length);
                    if (axis[i].Mode == SliceMode.Tile)
                        return start + Mathf.Repeat(local / (fraction * sourceLength * tileScale), 1) * fraction;
                    return start + local / length * fraction;
                }
                offset += length;
            }
            return 1;
        }

        private static long Count(SliceAxis axis, float source, float target, float tileScale, int limit)
        {
            long count = 0;
            var fixedFraction = axis.FixedFraction;
            for (var i = 0; i < axis.Count; i++)
            {
                var length = axis.BandLength(i, source, target, fixedFraction);
                if (length <= 0)
                    continue;
                var tiles = axis[i].Mode == SliceMode.Tile ?
                    System.Math.Ceiling((double)length / ((axis[i].End - axis.Start(i)) * source * tileScale)) : 1;
                count += (long)System.Math.Min(limit + 1, tiles);
                if (count > limit)
                    return limit + 1;
            }
            return count;
        }

        private static void BuildAxis(SliceAxis axis, float source, float target, float origin, float tileScale,
            float clipMin, float clipMax, List<Vector2> points, List<Vector2Int> edges)
        {
            points.Clear();
            edges.Clear();
            var offset = origin;
            var fixedFraction = axis.FixedFraction;
            for (var i = 0; i < axis.Count; i++)
            {
                var length = axis.BandLength(i, source, target, fixedFraction);
                var start = axis.Start(i);
                var end = axis[i].End;
                if (length > 0)
                {
                    if (axis[i].Mode != SliceMode.Tile)
                        AddSpan(offset, offset + length, start, end, clipMin, clipMax, points, edges);
                    else
                    {
                        var tileLength = (end - start) * source * tileScale;
                        var count = (int)System.Math.Ceiling((double)length / tileLength);
                        for (var tile = 0; tile < count; tile++)
                        {
                            var from = tile * tileLength;
                            var to = Mathf.Min(length, (tile + 1) * tileLength);
                            AddSpan(offset + from, offset + to, start, start + (end - start) * (to - from) / tileLength,
                                clipMin, clipMax, points, edges);
                        }
                    }
                }
                offset += length;
            }
        }

        private static void AddSpan(float from, float to, float uvFrom, float uvTo, float clipMin, float clipMax,
            List<Vector2> points, List<Vector2Int> edges)
        {
            var visibleFrom = Mathf.Max(uvFrom, clipMin);
            var visibleTo = Mathf.Min(uvTo, clipMax);
            if (visibleTo <= visibleFrom || to <= from)
                return;
            var start = new Vector2(Mathf.Lerp(from, to, (visibleFrom - uvFrom) / (uvTo - uvFrom)), visibleFrom);
            var finish = new Vector2(Mathf.Lerp(from, to, (visibleTo - uvFrom) / (uvTo - uvFrom)), visibleTo);
            var index = points.Count - 1;
            if (index < 0 || points[index] != start)
            {
                index = points.Count;
                points.Add(start);
            }
            points.Add(finish);
            edges.Add(new Vector2Int(index, points.Count - 1));
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
