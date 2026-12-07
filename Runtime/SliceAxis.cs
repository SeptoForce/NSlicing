using System;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace SeptoForce.NSlicing
{
    [MovedFrom(true, sourceNamespace: "Franko.NSlicing", sourceAssembly: "Franko.NSlicing")]
    public enum SliceMode { Fixed, Stretch, Tile }

    [Serializable]
    [MovedFrom(true, sourceNamespace: "Franko.NSlicing", sourceAssembly: "Franko.NSlicing")]
    public struct SliceBand
    {
        [SerializeField] private float end;
        [SerializeField] private SliceMode mode;

        public float End => end;
        public SliceMode Mode => mode;

        public SliceBand(float end, SliceMode mode)
        {
            this.end = end;
            this.mode = mode;
        }
    }

    [Serializable]
    [MovedFrom(true, sourceNamespace: "Franko.NSlicing", sourceAssembly: "Franko.NSlicing")]
    public sealed class SliceAxis
    {
        [SerializeField] private SliceBand[] bands = { new SliceBand(1, SliceMode.Stretch) };

        public int Count => bands.Length;
        public SliceBand this[int index] => bands[index];

        public SliceAxis() { }

        public SliceAxis(params SliceBand[] bands)
        {
            if (!IsValid(bands))
                throw new ArgumentException("Bands need increasing normalized ends, a final end of 1, and valid modes.", nameof(bands));
            this.bands = (SliceBand[])bands.Clone();
        }

        public float Start(int index) => index == 0 ? 0 : bands[index - 1].End;

        public float FixedFraction
        {
            get
            {
                var total = 0f;
                for (var i = 0; i < Count; i++)
                    if (bands[i].Mode == SliceMode.Fixed)
                        total += bands[i].End - Start(i);
                return total;
            }
        }

        public float BandLength(int index, float sourceLength, float targetLength)
            => BandLength(index, sourceLength, targetLength, FixedFraction);

        internal float BandLength(int index, float sourceLength, float targetLength, float fixedFraction)
        {
            var fraction = bands[index].End - Start(index);
            var fixedLength = fixedFraction * sourceLength;
            if (fixedFraction >= 0.999999f)
                return fraction * targetLength;
            if (bands[index].Mode == SliceMode.Fixed)
                return fraction * sourceLength * (fixedLength > targetLength ? targetLength / fixedLength : 1);
            return fraction / (1 - fixedFraction) * Mathf.Max(0, targetLength - fixedLength);
        }

        public SliceBand[] CopyBands() => (SliceBand[])bands.Clone();

        internal bool IsValid() => IsValid(bands);

        private static bool IsValid(SliceBand[] values)
        {
            if (values == null || values.Length == 0 || values.Length > NSliceMeshBuilder.AbsoluteQuadLimit)
                return false;
            var previous = 0f;
            for (var i = 0; i < values.Length; i++)
            {
                var value = values[i];
                if (float.IsNaN(value.End) || float.IsInfinity(value.End) || value.End <= previous || value.End > 1 ||
                    value.Mode < SliceMode.Fixed || value.Mode > SliceMode.Tile)
                    return false;
                previous = value.End;
            }
            return previous == 1;
        }
    }
}
