using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SeptoForce.NSlicing.Tests
{
    public sealed class NSliceModifierTests
    {
        private GameObject canvas;
        private GameObject item;
        private Image image;
        private NSliceModifier modifier;
        private Texture2D texture;
        private Sprite sprite;
        private Sprite variant;
        private NSliceDefinition definition;
        private VertexHelper mesh;

        [SetUp]
        public void SetUp()
        {
            texture = new Texture2D(100, 100);
            sprite = Sprite.Create(texture, new Rect(0, 0, 100, 100), Vector2.one * 0.5f, 100);
            variant = Sprite.Create(texture, new Rect(25, 20, 50, 40), Vector2.one * 0.5f, 100);
            definition = ScriptableObject.CreateInstance<NSliceDefinition>();
            definition.Configure(sprite, Standard(), Standard());
            canvas = new GameObject("Modifier test canvas", typeof(Canvas));
            item = new GameObject("Existing Image", typeof(RectTransform), typeof(Image));
            item.transform.SetParent(canvas.transform, false);
            image = item.GetComponent<Image>();
            image.sprite = sprite;
            image.rectTransform.sizeDelta = new Vector2(300, 200);
            modifier = item.AddComponent<NSliceModifier>();
            modifier.Definition = definition;
            mesh = new VertexHelper();
        }

        [TearDown]
        public void TearDown()
        {
            mesh?.Dispose();
            Object.DestroyImmediate(canvas);
            Object.DestroyImmediate(definition);
            Object.DestroyImmediate(variant);
            Object.DestroyImmediate(sprite);
            Object.DestroyImmediate(texture);
        }

        [Test]
        public void AddingModifierPreservesExistingImageAndButtonReference()
        {
            Object.DestroyImmediate(modifier);
            var button = item.AddComponent<Button>();
            button.targetGraphic = image;
            image.color = Color.cyan;
            image.type = Image.Type.Sliced;
            image.raycastTarget = false;
            var originalMaterial = image.material;

            modifier = item.AddComponent<NSliceModifier>();
            modifier.Definition = definition;

            Assert.That(item.GetComponents<Image>().Length, Is.EqualTo(1));
            Assert.That(item.GetComponent<Image>(), Is.SameAs(image));
            Assert.That(button.targetGraphic, Is.SameAs(image));
            Assert.That(image.sprite, Is.SameAs(sprite));
            Assert.That(image.material, Is.SameAs(originalMaterial));
            Assert.That(image.color, Is.EqualTo(Color.cyan));
            Assert.That(image.type, Is.EqualTo(Image.Type.Sliced));
            Assert.That(image.raycastTarget, Is.False);
        }

        [Test]
        public void AddingModifierToEmptyObjectRequiresImage()
        {
            var empty = new GameObject("Empty UI object");
            try
            {
                empty.AddComponent<NSliceModifier>();
                Assert.That(empty.GetComponent<Image>(), Is.Not.Null);
                Assert.That(empty.GetComponent<RectTransform>(), Is.Not.Null);
            }
            finally { Object.DestroyImmediate(empty); }
        }

        [Test]
        public void ModifierReplacesImageGeometryAndKeepsFixedCorners()
        {
            modifier.ModifyMesh(mesh);
            Assert.That(modifier.GeneratedQuads, Is.EqualTo(9));
            Assert.That(mesh.currentVertCount, Is.EqualTo(16));
            var vertex = new UIVertex();
            mesh.PopulateUIVertex(ref vertex, 1);
            Assert.That(vertex.position.x, Is.EqualTo(-140).Within(0.001f));
            Assert.That(vertex.position.y, Is.EqualTo(-100).Within(0.001f));
            Assert.That(vertex.uv0.x, Is.EqualTo(0.1f).Within(0.001f));
        }

        [Test]
        public void ImageRebuildUsesModifierAndDisablingRestoresOrdinaryGeometry()
        {
            Mesh sliced = null;
            Mesh ordinary = null;
            try
            {
                image.Rebuild(CanvasUpdate.PreRender);
                sliced = image.canvasRenderer.GetMesh();
                Assert.That(sliced.vertexCount, Is.EqualTo(16));

                modifier.enabled = false;
                image.Rebuild(CanvasUpdate.PreRender);
                ordinary = image.canvasRenderer.GetMesh();
                Assert.That(ordinary.vertexCount, Is.EqualTo(4));
                Assert.That(image.sprite, Is.SameAs(sprite));
            }
            finally
            {
                Object.DestroyImmediate(sliced);
                Object.DestroyImmediate(ordinary);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void GeometryUsesImagesCurrentSpriteWithoutChangingDefinition(bool useOverride)
        {
            if (useOverride)
                image.overrideSprite = variant;
            else
                image.sprite = variant;

            modifier.ModifyMesh(mesh);

            var vertex = new UIVertex();
            mesh.PopulateUIVertex(ref vertex, 0);
            Assert.That(vertex.uv0.x, Is.EqualTo(0.25f).Within(0.001f));
            Assert.That(vertex.uv0.y, Is.EqualTo(0.2f).Within(0.001f));
            Assert.That(definition.Sprite, Is.SameAs(sprite));
            Assert.That(image.mainTexture, Is.SameAs(variant.texture));
            Assert.That(modifier.minWidth, Is.EqualTo(10).Within(0.001f));
        }

        [Test]
        public void UnconfiguredOrDisabledModifierLeavesOrdinaryImageVerticesUntouched()
        {
            mesh.AddVert(Vector3.one, Color.red, Vector2.one);
            modifier.Definition = null;
            modifier.ModifyMesh(mesh);
            Assert.That(mesh.currentVertCount, Is.EqualTo(1));

            modifier.Definition = definition;
            modifier.enabled = false;
            modifier.ModifyMesh(mesh);
            Assert.That(mesh.currentVertCount, Is.EqualTo(1));
        }

        [Test]
        public void DefinitionChangesRebuildOnlyWhileModifierIsEnabled()
        {
            var notifications = 0;
            image.RegisterDirtyVerticesCallback(() => notifications++);
            definition.SetAxis(true, new SliceAxis());
            Assert.That(notifications, Is.GreaterThan(0));

            modifier.enabled = false;
            notifications = 0;
            definition.SetAxis(true, Standard());
            Assert.That(notifications, Is.Zero);
        }

        [Test]
        public void FixedMinimumUsesImagePixelScaleAndLayoutElementCanOverride()
        {
            image.pixelsPerUnitMultiplier = 2;
            Assert.That(modifier.minWidth, Is.EqualTo(10).Within(0.001f));
            Assert.That(LayoutUtility.GetPreferredWidth(image.rectTransform), Is.EqualTo(100).Within(0.001f));

            var layout = item.AddComponent<LayoutElement>();
            layout.minWidth = 3;
            layout.preferredWidth = 7;
            Assert.That(LayoutUtility.GetMinWidth(image.rectTransform), Is.EqualTo(3));
            Assert.That(LayoutUtility.GetPreferredWidth(image.rectTransform), Is.EqualTo(7));
        }

        [Test]
        public void UnsupportedImageAlphaHitTestingKeepsOrdinaryRendering()
        {
            mesh.AddVert(Vector3.one, Color.white, Vector2.zero);
            image.alphaHitTestMinimumThreshold = 0.5f;
            Assert.That(modifier.GetProblem(), Does.Contain("alpha hit testing"));
            modifier.ModifyMesh(mesh);
            Assert.That(mesh.currentVertCount, Is.EqualTo(1));
        }

        private static SliceAxis Standard() => new SliceAxis(new SliceBand(0.1f, SliceMode.Fixed),
            new SliceBand(0.9f, SliceMode.Stretch), new SliceBand(1, SliceMode.Fixed));
    }
}
