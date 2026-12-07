using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;
using UnityEngine.Scripting.APIUpdating;

namespace SeptoForce.NSlicing
{
    [AddComponentMenu("UI/N-Slice Image")]
    [MovedFrom(true, sourceNamespace: "Franko.NSlicing", sourceAssembly: "Franko.NSlicing")]
    public sealed class NSliceImage : UnityEngine.UI.Image
    {
        [SerializeField] private NSliceDefinition definition;
        [SerializeField, Range(1, NSliceMeshBuilder.AbsoluteQuadLimit)] private int quadLimit = NSliceMeshBuilder.DefaultQuadLimit;

        private readonly NSliceMeshBuilder builder = new NSliceMeshBuilder();
        private NSliceDefinition subscribedDefinition;

        public NSliceDefinition Definition
        {
            get => definition;
            set
            {
                if (definition == value)
                    return;
                definition = value;
                RefreshDefinition();
            }
        }

        public int QuadLimit
        {
            get => quadLimit;
            set
            {
                var clamped = Mathf.Clamp(value, 1, NSliceMeshBuilder.AbsoluteQuadLimit);
                if (quadLimit == clamped)
                    return;
                quadLimit = clamped;
                SetVerticesDirty();
            }
        }

        public int GeneratedQuads => builder.QuadCount;
        public int GeneratedVertices => builder.VertexCount;
        public float EffectiveTileScale => builder.TileScale;
        public bool GridExceedsBudget => builder.GridExceedsBudget;
        public override float minWidth => Minimum(true);
        public override float minHeight => Minimum(false);
        public override float preferredWidth => definition && definition.Sprite ? definition.Sprite.rect.width / UnitScale : 0;
        public override float preferredHeight => definition && definition.Sprite ? definition.Sprite.rect.height / UnitScale : 0;

        private float UnitScale => Mathf.Max(0.0001f, pixelsPerUnit * pixelsPerUnitMultiplier);

        protected override void OnEnable()
        {
            base.OnEnable();
            RefreshDefinition();
        }

        protected override void OnDisable()
        {
            Unsubscribe();
            base.OnDisable();
        }

        protected override void OnPopulateMesh(VertexHelper mesh) =>
            builder.Build(mesh, definition, GetPixelAdjustedRect(), UnitScale, color, quadLimit);

        public override void SetNativeSize()
        {
            if (!definition || !definition.Sprite)
                return;
            rectTransform.anchorMax = rectTransform.anchorMin;
            rectTransform.sizeDelta = definition.Sprite.rect.size / UnitScale;
            SetAllDirty();
        }

        public override bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
        {
            if (alphaHitTestMinimumThreshold <= 0 || !definition || !definition.Sprite)
                return true;
            if (alphaHitTestMinimumThreshold > 1 || definition.GetProblem() != null ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, eventCamera, out var local))
                return false;
            var rect = GetPixelAdjustedRect();
            if (!rect.Contains(local) || rect.width <= 0 || rect.height <= 0)
                return false;
            var source = definition.Sprite;
            if (!source.texture.isReadable)
                return true;
            var u = NSliceMeshBuilder.MapPosition(definition.Horizontal, source.rect.width / UnitScale, rect.width,
                local.x - rect.x, builder.TileScale);
            var v = NSliceMeshBuilder.MapPosition(definition.Vertical, source.rect.height / UnitScale, rect.height,
                local.y - rect.y, builder.TileScale);
            var padding = DataUtility.GetPadding(source);
            var left = padding.x / source.rect.width;
            var bottom = padding.y / source.rect.height;
            var width = 1 - (padding.x + padding.z) / source.rect.width;
            var height = 1 - (padding.y + padding.w) / source.rect.height;
            if (width <= 0 || height <= 0 || u < left || u > left + width || v < bottom || v > bottom + height)
                return false;
            var uv = DataUtility.GetOuterUV(source);
            return source.texture.GetPixelBilinear(Mathf.Lerp(uv.x, uv.z, (u - left) / width),
                Mathf.Lerp(uv.y, uv.w, (v - bottom) / height)).a >= alphaHitTestMinimumThreshold;
        }

        private float Minimum(bool columns)
        {
            if (!definition || !definition.Sprite || definition.GetProblem() != null)
                return 0;
            return (columns ? definition.Horizontal.FixedFraction * definition.Sprite.rect.width :
                definition.Vertical.FixedFraction * definition.Sprite.rect.height) / UnitScale;
        }

        private void RefreshDefinition()
        {
            if (subscribedDefinition != definition || !isActiveAndEnabled)
            {
                Unsubscribe();
                if (definition && isActiveAndEnabled)
                {
                    subscribedDefinition = definition;
                    subscribedDefinition.Changed += DefinitionChanged;
                }
            }
            DefinitionChanged();
        }

        private void Unsubscribe()
        {
            if (subscribedDefinition)
                subscribedDefinition.Changed -= DefinitionChanged;
            subscribedDefinition = null;
        }

        private void DefinitionChanged()
        {
            sprite = definition ? definition.Sprite : null;
            SetAllDirty();
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            quadLimit = Mathf.Clamp(quadLimit, 1, NSliceMeshBuilder.AbsoluteQuadLimit);
            RefreshDefinition();
        }
#endif
    }
}
