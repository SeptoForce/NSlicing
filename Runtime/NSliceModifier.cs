using UnityEngine;
using UnityEngine.UI;

namespace SeptoForce.NSlicing
{
    [AddComponentMenu("UI/N-Slicing")]
    [RequireComponent(typeof(Image)), DisallowMultipleComponent]
    public sealed class NSliceModifier : BaseMeshEffect, ILayoutElement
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
                SetDirty();
            }
        }

        public int GeneratedQuads => builder.QuadCount;
        public int GeneratedVertices => builder.VertexCount;
        public float EffectiveTileScale => builder.TileScale;
        public bool GridExceedsBudget => builder.GridExceedsBudget;
        public float minWidth => Minimum(true);
        public float minHeight => Minimum(false);
        public float preferredWidth => Preferred(true);
        public float preferredHeight => Preferred(false);
        public float maxWidth => -1;
        public float maxHeight => -1;
        public float flexibleWidth => -1;
        public float flexibleHeight => -1;
        public int layoutPriority => 0;

        private Image Target => graphic as Image;
        private Sprite Source => Target ? Target.overrideSprite : null;
        private float UnitScale => Mathf.Max(0.0001f, Target.pixelsPerUnit * Target.pixelsPerUnitMultiplier);

        public override bool IsActive() => base.IsActive() && Target && Target.isActiveAndEnabled;

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || GetProblem() != null)
                return;
            builder.Build(mesh, definition, Source, Target.GetPixelAdjustedRect(), UnitScale, Target.color, quadLimit);
        }

        public string GetProblem()
        {
            if (!Target)
                return "N-Slicing requires an Image component.";
            if (Target is NSliceImage)
                return "Use N-Slicing with a standard Image. N-Slice Image already provides its own slicing.";
            if (!definition)
                return "Assign an N-Slice Definition.";
            if (Target.alphaHitTestMinimumThreshold > 0)
                return "Image alpha hit testing does not support N-Slicing. Set Alpha Hit Test Minimum Threshold to zero.";
            return definition.GetProblem(Source);
        }

        public void CalculateLayoutInputHorizontal() { }
        public void CalculateLayoutInputVertical() { }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (Target)
                Target.RegisterDirtyVerticesCallback(MarkLayoutDirty);
            RefreshDefinition();
        }

        protected override void OnDisable()
        {
            Unsubscribe();
            if (Target)
                Target.UnregisterDirtyVerticesCallback(MarkLayoutDirty);
            base.OnDisable();
            MarkLayoutDirty();
        }

        protected override void OnDidApplyAnimationProperties()
        {
            base.OnDidApplyAnimationProperties();
            RefreshDefinition();
        }

        private float Minimum(bool columns)
        {
            if (!IsActive() || GetProblem() != null)
                return -1;
            return (columns ? definition.Horizontal.FixedFraction * Source.rect.width :
                definition.Vertical.FixedFraction * Source.rect.height) / UnitScale;
        }

        private float Preferred(bool columns)
        {
            if (!IsActive() || GetProblem() != null)
                return -1;
            return (columns ? Source.rect.width : Source.rect.height) / Mathf.Max(0.0001f, Target.pixelsPerUnit);
        }

        private void RefreshDefinition()
        {
            if (subscribedDefinition != definition || !isActiveAndEnabled)
            {
                Unsubscribe();
                if (definition && isActiveAndEnabled)
                {
                    subscribedDefinition = definition;
                    subscribedDefinition.Changed += SetDirty;
                }
            }
            SetDirty();
        }

        private void Unsubscribe()
        {
            if (subscribedDefinition)
                subscribedDefinition.Changed -= SetDirty;
            subscribedDefinition = null;
        }

        private void SetDirty()
        {
            if (Target)
                Target.SetVerticesDirty();
            MarkLayoutDirty();
        }

        private void MarkLayoutDirty()
        {
            if (Target && !CanvasUpdateRegistry.IsRebuildingLayout() && !CanvasUpdateRegistry.IsRebuildingGraphics())
                LayoutRebuilder.MarkLayoutForRebuild(Target.rectTransform);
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
