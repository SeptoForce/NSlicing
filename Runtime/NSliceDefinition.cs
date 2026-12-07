using System;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace SeptoForce.NSlicing
{
    [CreateAssetMenu(menuName = "UI/N-Slice Definition", fileName = "NSliceDefinition")]
    [MovedFrom(true, sourceNamespace: "Franko.NSlicing", sourceAssembly: "Franko.NSlicing")]
    public sealed class NSliceDefinition : ScriptableObject
    {
        [SerializeField] private Sprite sprite;
        [SerializeField] private SliceAxis horizontal = new SliceAxis();
        [SerializeField] private SliceAxis vertical = new SliceAxis();

        public Sprite Sprite => sprite;
        public SliceAxis Horizontal => horizontal;
        public SliceAxis Vertical => vertical;
        public event Action Changed;

        public void Configure(Sprite source, SliceAxis columns, SliceAxis rows)
        {
            if (columns == null || rows == null || !columns.IsValid() || !rows.IsValid())
                throw new ArgumentException("Both axes must contain valid slice bands.");
            if ((long)columns.Count * rows.Count > NSliceMeshBuilder.AbsoluteQuadLimit)
                throw new ArgumentException("The grid exceeds the uGUI mesh budget of 16000 cells.");
            sprite = source;
            horizontal = columns;
            vertical = rows;
            Changed?.Invoke();
        }

        public void SetSprite(Sprite source) => Configure(source, horizontal, vertical);

        public void SetAxis(bool columns, SliceAxis axis) =>
            Configure(sprite, columns ? axis : horizontal, columns ? vertical : axis);

        public void UseSpriteBorders()
        {
            if (!sprite)
                return;
            Configure(sprite, FromBorders(sprite.border.x, sprite.border.z, sprite.rect.width),
                FromBorders(sprite.border.y, sprite.border.w, sprite.rect.height));
        }

        public string GetProblem() => GetProblem(sprite);

        public string GetProblem(Sprite source)
        {
            if (!source)
                return "Assign a source sprite.";
            if (horizontal == null || vertical == null || !horizontal.IsValid() || !vertical.IsValid())
                return "Slice ends must increase from 0 to 1 without overlapping or empty bands.";
            if ((long)horizontal.Count * vertical.Count > NSliceMeshBuilder.AbsoluteQuadLimit)
                return "The grid exceeds 16000 cells. Remove some cuts.";
            if (source.packed && (source.packingMode == SpritePackingMode.Tight || source.packingRotation != SpritePackingRotation.None))
                return "Disable Tight Packing and Allow Rotation on this sprite's atlas.";
            return null;
        }

        private static SliceAxis FromBorders(float first, float last, float length)
        {
            if (first <= 0 && last <= 0 || first + last >= length)
                return new SliceAxis();
            if (first <= 0)
                return new SliceAxis(new SliceBand(1 - last / length, SliceMode.Stretch), new SliceBand(1, SliceMode.Fixed));
            if (last <= 0)
                return new SliceAxis(new SliceBand(first / length, SliceMode.Fixed), new SliceBand(1, SliceMode.Stretch));
            return new SliceAxis(new SliceBand(first / length, SliceMode.Fixed),
                new SliceBand(1 - last / length, SliceMode.Stretch), new SliceBand(1, SliceMode.Fixed));
        }

        private void OnValidate() => Changed?.Invoke();
    }
}
