using System;
using System.Diagnostics;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SeptoForce.NSlicing.Tests
{
    public sealed class NSlicingTests
    {
        private Texture2D texture;
        private Sprite sprite;
        private NSliceDefinition data;
        private VertexHelper helper;
        private NSliceMeshBuilder builder;

        [SetUp]
        public void SetUp()
        {
            texture = new Texture2D(100, 100);
            sprite = Sprite.Create(texture, new Rect(0, 0, 100, 100), Vector2.one * 0.5f, 100, 0, SpriteMeshType.FullRect,
                new Vector4(10, 10, 10, 10));
            data = ScriptableObject.CreateInstance<NSliceDefinition>();
            data.Configure(sprite, Standard(), Standard());
            helper = new VertexHelper();
            builder = new NSliceMeshBuilder();
        }

        [TearDown]
        public void TearDown()
        {
            helper.Dispose();
            Object.DestroyImmediate(data);
            Object.DestroyImmediate(sprite);
            Object.DestroyImmediate(texture);
        }

        [Test]
        public void CornersKeepSourceSizeAndGridSharesVertices()
        {
            Build(300, 200);
            Assert.That(builder.QuadCount, Is.EqualTo(9));
            Assert.That(builder.VertexCount, Is.EqualTo(16));
            AssertVertex(1, 10, 0, 0.1f, 0);
            AssertVertex(2, 290, 0, 0.9f, 0);
            AssertVertex(4, 0, 10, 0, 0.1f);
            AssertVertex(8, 0, 190, 0, 0.9f);
        }

        [Test]
        public void InteriorOrnamentRemainsFixedAndCentered()
        {
            var axis = Five(SliceMode.Stretch);
            data.Configure(sprite, axis, axis);
            Build(500, 300);
            Assert.That(builder.QuadCount, Is.EqualTo(25));
            Assert.That(builder.VertexCount, Is.EqualTo(36));
            AssertVertex(2, 240, 0, 0.4f, 0);
            AssertVertex(3, 260, 0, 0.6f, 0);
        }

        [Test]
        public void ShrinkingBelowFixedMinimumCollapsesFlexibleSpace()
        {
            Build(10, 10);
            Assert.That(builder.QuadCount, Is.EqualTo(4));
            AssertVertex(1, 5, 0, 0.1f, 0);
            AssertFiniteAndBounded(10, 10);
        }

        [Test]
        public void EntirelyFixedAxisScalesAsOnePiece()
        {
            var axis = new SliceAxis(new SliceBand(0.4f, SliceMode.Fixed), new SliceBand(1, SliceMode.Fixed));
            data.Configure(sprite, axis, axis);
            Build(200, 200);
            AssertVertex(1, 80, 0, 0.4f, 0);
        }

        [Test]
        public void RemainingSpaceUsesSourceProportions()
        {
            var axis = new SliceAxis(new SliceBand(0.1f, SliceMode.Fixed), new SliceBand(0.4f, SliceMode.Stretch),
                new SliceBand(1, SliceMode.Stretch));
            Assert.That(axis.BandLength(1, 100, 310), Is.EqualTo(100).Within(0.001f));
            Assert.That(axis.BandLength(2, 100, 310), Is.EqualTo(200).Within(0.001f));
        }

        [Test]
        public void PartialTileClipsUvsInsteadOfSquashingPattern()
        {
            data.Configure(sprite, new SliceAxis(new SliceBand(1, SliceMode.Tile)), new SliceAxis());
            Build(250, 50);
            Assert.That(builder.QuadCount, Is.EqualTo(3));
            var vertex = new UIVertex();
            helper.PopulateUIVertex(ref vertex, builder.VertexCount - 1);
            Assert.That(vertex.position.x, Is.EqualTo(250).Within(0.001f));
            Assert.That(vertex.uv0.x, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(builder.TileScale, Is.EqualTo(1));
        }

        [Test]
        public void TiledBordersAndCenterStayWithinDestination()
        {
            var axis = Five(SliceMode.Tile);
            data.Configure(sprite, axis, axis);
            Build(537, 281);
            AssertFiniteAndBounded(537, 281);
            Assert.That(builder.TileScale, Is.EqualTo(1));
        }

        [TestCase(1)]
        [TestCase(16)]
        [TestCase(257)]
        [TestCase(4096)]
        [TestCase(16000)]
        public void HugeTileDemandRespectsQuadAndVertexBudgets(int limit)
        {
            var tiled = new SliceAxis(new SliceBand(1, SliceMode.Tile));
            data.Configure(sprite, tiled, tiled);
            builder.Build(helper, data, new Rect(0, 0, 100000, 73000), 1, Color.white, limit);
            Assert.That(builder.QuadCount, Is.InRange(1, limit));
            Assert.That(builder.VertexCount, Is.LessThan(65000));
            Assert.That(builder.TileScale, Is.GreaterThan(1));
            AssertFiniteAndBounded(100000, 73000);
        }

        [Test]
        public void BaseGridLargerThanBudgetProducesExplicitFailure()
        {
            builder.Build(helper, data, new Rect(0, 0, 200, 200), 1, Color.white, 4);
            Assert.That(builder.GridExceedsBudget, Is.True);
            Assert.That(helper.currentVertCount, Is.Zero);
        }

        [Test]
        public void RectangularGridDoesNotRequireOddOrMatchingAxisCounts()
        {
            data.Configure(sprite, new SliceAxis(new SliceBand(0.5f, SliceMode.Stretch), new SliceBand(1, SliceMode.Tile)), Five(SliceMode.Stretch));
            Build(100, 100);
            Assert.That(builder.QuadCount, Is.EqualTo(10));
        }

        [Test]
        public void AtlasSubrectUsesSpriteUvs()
        {
            var sub = Sprite.Create(texture, new Rect(25, 20, 50, 40), Vector2.one * 0.5f, 100, 0, SpriteMeshType.FullRect);
            try
            {
                data.Configure(sub, new SliceAxis(), new SliceAxis());
                Build(500, 400);
                AssertVertex(0, 0, 0, 0.25f, 0.2f);
                AssertVertex(3, 500, 400, 0.75f, 0.6f);
            }
            finally { Object.DestroyImmediate(sub); }
        }

        [TestCase(0, 0)]
        [TestCase(-1, 100)]
        [TestCase(100, -1)]
        [TestCase(float.NaN, 100)]
        [TestCase(float.PositiveInfinity, 100)]
        public void InvalidDestinationClearsPreviousGeometry(float width, float height)
        {
            Build(200, 200);
            Build(width, height);
            Assert.That(helper.currentVertCount, Is.Zero);
        }

        [Test]
        public void InvalidAxesAreRejectedWithoutChangingDefinition()
        {
            Assert.Throws<ArgumentException>(() => new SliceAxis(new SliceBand(0.5f, SliceMode.Fixed), new SliceBand(0.4f, SliceMode.Tile)));
            Assert.Throws<ArgumentException>(() => new SliceAxis(new SliceBand(float.NaN, SliceMode.Stretch)));
            Assert.Throws<ArgumentException>(() => new SliceAxis(new SliceBand(0, SliceMode.Fixed), new SliceBand(1, SliceMode.Tile)));
            Assert.Throws<ArgumentException>(() => new SliceAxis(new SliceBand(0.5f, SliceMode.Stretch)));
            Assert.Throws<ArgumentException>(() => data.Configure(sprite, null, Standard()));
            Assert.That(data.Horizontal.Count, Is.EqualTo(3));
        }

        [Test]
        public void AxisDoesNotExposeMutableBackingArray()
        {
            var values = new[] { new SliceBand(1, SliceMode.Stretch) };
            var axis = new SliceAxis(values);
            values[0] = new SliceBand(1, SliceMode.Fixed);
            var copy = axis.CopyBands();
            copy[0] = new SliceBand(1, SliceMode.Tile);
            Assert.That(axis[0].Mode, Is.EqualTo(SliceMode.Stretch));
        }

        [Test]
        public void DefinitionNotifiesConsumersOnceAndImportsNativeBorders()
        {
            var notifications = 0;
            data.Changed += () => notifications++;
            data.UseSpriteBorders();
            Assert.That(notifications, Is.EqualTo(1));
            Assert.That(data.Horizontal[0].End, Is.EqualTo(0.1f));
            Assert.That(data.Vertical[1].Mode, Is.EqualTo(SliceMode.Stretch));
        }

        [Test]
        public void PointerMappingFollowsFixedStretchedAndTiledArtwork()
        {
            Assert.That(NSliceMeshBuilder.MapPosition(Standard(), 100, 300, 5), Is.EqualTo(0.05f).Within(0.0001f));
            Assert.That(NSliceMeshBuilder.MapPosition(Standard(), 100, 300, 150), Is.EqualTo(0.5f).Within(0.0001f));
            Assert.That(NSliceMeshBuilder.MapPosition(new SliceAxis(new SliceBand(1, SliceMode.Tile)), 100, 250, 225),
                Is.EqualTo(0.25f).Within(0.0001f));
        }

        [TestCase(SliceMode.Stretch)]
        [TestCase(SliceMode.Tile)]
        public void WarmMeshRebuildsAllocateNoManagedMemory(SliceMode mode)
        {
            data.Configure(sprite, Five(mode), Five(mode));
            for (var i = 0; i < 32; i++) Build(537, 281);
            var timer = new Stopwatch();
            var before = GC.GetAllocatedBytesForCurrentThread();
            timer.Start();
            for (var i = 0; i < 1000; i++) Build(537, 281);
            timer.Stop();
            var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            TestContext.WriteLine($"{mode}: {builder.QuadCount} quads, {builder.VertexCount} vertices, {bytes} bytes / 1000 warm rebuilds, {timer.Elapsed.TotalMilliseconds:0.###} ms total.");
            Assert.That(bytes, Is.Zero);
        }

        private void Build(float width, float height) => builder.Build(helper, data, new Rect(0, 0, width, height), 1, Color.white);

        private void AssertVertex(int index, float x, float y, float u, float v)
        {
            var vertex = new UIVertex();
            helper.PopulateUIVertex(ref vertex, index);
            Assert.That(vertex.position.x, Is.EqualTo(x).Within(0.001f));
            Assert.That(vertex.position.y, Is.EqualTo(y).Within(0.001f));
            Assert.That(vertex.uv0.x, Is.EqualTo(u).Within(0.001f));
            Assert.That(vertex.uv0.y, Is.EqualTo(v).Within(0.001f));
        }

        private void AssertFiniteAndBounded(float width, float height)
        {
            var vertex = new UIVertex();
            for (var i = 0; i < helper.currentVertCount; i++)
            {
                helper.PopulateUIVertex(ref vertex, i);
                Assert.That(vertex.position.x, Is.InRange(0, width + 0.01f));
                Assert.That(vertex.position.y, Is.InRange(0, height + 0.01f));
                Assert.That(vertex.uv0.x, Is.InRange(0, 1));
                Assert.That(vertex.uv0.y, Is.InRange(0, 1));
            }
        }

        private static SliceAxis Standard() => new SliceAxis(new SliceBand(0.1f, SliceMode.Fixed),
            new SliceBand(0.9f, SliceMode.Stretch), new SliceBand(1, SliceMode.Fixed));

        private static SliceAxis Five(SliceMode mode) => new SliceAxis(new SliceBand(0.1f, SliceMode.Fixed),
            new SliceBand(0.4f, mode), new SliceBand(0.6f, SliceMode.Fixed), new SliceBand(0.9f, mode), new SliceBand(1, SliceMode.Fixed));
    }
}
