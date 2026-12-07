using System;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace SeptoForce.NSlicing.Editor
{
    [MovedFrom(true, sourceNamespace: "Franko.NSlicing.Editor", sourceAssembly: "Franko.NSlicing.Editor")]
    public sealed class NSliceEditing
    {
        private readonly NSliceDefinition definition;

        public NSliceEditing(NSliceDefinition definition)
        {
            this.definition = definition ? definition : throw new ArgumentNullException(nameof(definition));
        }

        public int SourceLength(bool columns) => definition.Sprite
            ? Mathf.Max(1, Mathf.RoundToInt(columns ? definition.Sprite.rect.width : definition.Sprite.rect.height)) : 100;

        public int CutDistance(bool columns, int index, bool fromFarEdge = false)
        {
            var position = Mathf.RoundToInt(Axis(columns)[index].End * SourceLength(columns));
            return fromFarEdge ? SourceLength(columns) - position : position;
        }

        public void GetCutLimits(bool columns, int index, out int min, out int max)
        {
            var axis = Axis(columns);
            var pixels = SourceLength(columns);
            min = Mathf.RoundToInt(axis.Start(index) * pixels) + 1;
            max = Mathf.RoundToInt(axis[index + 1].End * pixels) - 1;
        }

        public string GetGridProblem(int columns, int rows)
        {
            if (columns < 1 || rows < 1 || (long)columns * rows > NSliceMeshBuilder.AbsoluteQuadLimit)
                return "Use positive dimensions totaling at most 16000 cells.";
            if (columns > SourceLength(true) || rows > SourceLength(false))
                return "Whole-pixel bands require at most one column per source pixel of width and one row per pixel of height.";
            return null;
        }

        public bool ApplyGrid(int columns, int rows) => ConfigureGrid(columns, rows, true);

        public bool Preset(int count) => ConfigureGrid(count, count, false);

        public bool MoveCut(bool columns, int index, float value)
        {
            var axis = Axis(columns);
            if (index < 0 || index >= axis.Count - 1 || float.IsNaN(value) || float.IsInfinity(value))
                return false;
            GetCutLimits(columns, index, out var min, out var max);
            if (min > max)
                return false;
            var pixels = SourceLength(columns);
            value = Mathf.RoundToInt(Mathf.Clamp(value * pixels, min, max)) / (float)pixels;
            if (Mathf.Approximately(value, axis[index].End))
                return false;
            var bands = axis.CopyBands();
            bands[index] = new SliceBand(value, bands[index].Mode);
            definition.SetAxis(columns, new SliceAxis(bands));
            return true;
        }

        public bool MoveCutPixels(bool columns, int index, int distance, bool fromFarEdge = false)
        {
            var position = distance / (float)SourceLength(columns);
            return MoveCut(columns, index, fromFarEdge ? 1 - position : position);
        }

        public bool CanSplit(bool columns, int index)
        {
            var axis = Axis(columns);
            if (index < 0 || index >= axis.Count)
                return false;
            var pixels = SourceLength(columns);
            return GetGridProblem(definition.Horizontal.Count + (columns ? 1 : 0),
                definition.Vertical.Count + (columns ? 0 : 1)) == null &&
                Mathf.RoundToInt(axis[index].End * pixels) - Mathf.RoundToInt(axis.Start(index) * pixels) >= 2;
        }

        public bool Split(bool columns, int index)
        {
            if (!CanSplit(columns, index))
                throw new ArgumentException("This band has no room for another whole-pixel cut within the grid limit.");
            var axis = Axis(columns);
            var pixels = SourceLength(columns);
            var min = Mathf.RoundToInt(axis.Start(index) * pixels) + 1;
            var max = Mathf.RoundToInt(axis[index].End * pixels) - 1;
            var midpoint = Mathf.Clamp(Mathf.RoundToInt((axis.Start(index) + axis[index].End) * pixels * 0.5f), min, max);
            var bands = new SliceBand[axis.Count + 1];
            for (var i = 0; i < index; i++) bands[i] = axis[i];
            bands[index] = new SliceBand(midpoint / (float)pixels, axis[index].Mode);
            for (var i = index; i < axis.Count; i++) bands[i + 1] = axis[i];
            definition.SetAxis(columns, new SliceAxis(bands));
            return true;
        }

        public bool MergeNext(bool columns, int index)
        {
            var axis = Axis(columns);
            if (index < 0 || index >= axis.Count - 1)
                throw new ArgumentException("Choose a band with a following band to merge.");
            var bands = new SliceBand[axis.Count - 1];
            for (var i = 0; i < index; i++) bands[i] = axis[i];
            bands[index] = new SliceBand(axis[index + 1].End, axis[index].Mode);
            for (var i = index + 2; i < axis.Count; i++) bands[i - 1] = axis[i];
            definition.SetAxis(columns, new SliceAxis(bands));
            return true;
        }

        public bool SetMode(bool columns, int index, SliceMode mode)
        {
            var axis = Axis(columns);
            if (axis[index].Mode == mode)
                return false;
            var bands = axis.CopyBands();
            bands[index] = new SliceBand(bands[index].End, mode);
            definition.SetAxis(columns, new SliceAxis(bands));
            return true;
        }

        public bool UseSpriteBorders()
        {
            if (!definition.Sprite)
                return false;
            var border = definition.Sprite.border;
            var size = definition.Sprite.rect.size;
            definition.Configure(definition.Sprite, CreateBorderAxis(border.x, border.z, Mathf.RoundToInt(size.x)),
                CreateBorderAxis(border.y, border.w, Mathf.RoundToInt(size.y)));
            return true;
        }

        private SliceAxis Axis(bool columns) => columns ? definition.Horizontal : definition.Vertical;

        private bool ConfigureGrid(int columns, int rows, bool preserveUnchanged)
        {
            var problem = GetGridProblem(columns, rows);
            if (problem != null)
                throw new ArgumentException(problem);
            var sameColumns = columns == definition.Horizontal.Count;
            var sameRows = rows == definition.Vertical.Count;
            if (preserveUnchanged && sameColumns && sameRows)
                return false;
            definition.Configure(definition.Sprite,
                preserveUnchanged && sameColumns ? definition.Horizontal : CreateGridAxis(columns, SourceLength(true)),
                preserveUnchanged && sameRows ? definition.Vertical : CreateGridAxis(rows, SourceLength(false)));
            return true;
        }

        private static SliceAxis CreateGridAxis(int count, int pixels)
        {
            var bands = new SliceBand[count];
            for (var i = 0; i < count; i++)
                bands[i] = new SliceBand(Mathf.RoundToInt((i + 1f) * pixels / count) / (float)pixels,
                    i % 2 == 0 ? SliceMode.Fixed : SliceMode.Stretch);
            return new SliceAxis(bands);
        }

        private static SliceAxis CreateBorderAxis(float first, float last, int pixels)
        {
            var start = Mathf.Clamp(Mathf.RoundToInt(first), 0, pixels);
            var end = Mathf.Clamp(Mathf.RoundToInt(last), 0, pixels);
            if (start + end == 0 || start + end >= pixels)
                return new SliceAxis();
            if (start == 0)
                return new SliceAxis(new SliceBand((pixels - end) / (float)pixels, SliceMode.Stretch), new SliceBand(1, SliceMode.Fixed));
            if (end == 0)
                return new SliceAxis(new SliceBand(start / (float)pixels, SliceMode.Fixed), new SliceBand(1, SliceMode.Stretch));
            return new SliceAxis(new SliceBand(start / (float)pixels, SliceMode.Fixed),
                new SliceBand((pixels - end) / (float)pixels, SliceMode.Stretch), new SliceBand(1, SliceMode.Fixed));
        }
    }
}
