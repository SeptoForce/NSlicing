using System;
using SeptoForce.NSlicing.Editor;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SeptoForce.NSlicing.Tests
{
    public sealed class NSliceEditingTests
    {
        private Texture2D texture;
        private Sprite sprite;
        private NSliceDefinition definition;
        private NSliceEditing edits;

        [SetUp]
        public void SetUp()
        {
            texture = new Texture2D(200, 200);
            sprite = Sprite.Create(texture, new Rect(0, 0, 100, 60), Vector2.one * 0.5f, 100, 0,
                SpriteMeshType.FullRect, new Vector4(10.4f, 5.6f, 20.6f, 8.4f));
            definition = ScriptableObject.CreateInstance<NSliceDefinition>();
            definition.Configure(sprite, Axis(0.2f, 0.8f), Axis(0.25f, 0.75f));
            edits = new NSliceEditing(definition);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(definition);
            Object.DestroyImmediate(sprite);
            Object.DestroyImmediate(texture);
        }

        [Test]
        public void ReadingLegacyCutsDoesNotSnapOrNotify()
        {
            definition.SetAxis(true, Axis(0.123f, 0.805f));
            var horizontal = definition.Horizontal;
            var notifications = 0;
            definition.Changed += () => notifications++;
            var reader = new NSliceEditing(definition);
            Assert.That(reader.CutDistance(true, 0), Is.EqualTo(12));
            Assert.That(reader.CutDistance(true, 0, true), Is.EqualTo(88));
            reader.GetCutLimits(true, 0, out var min, out var max);
            Assert.That(min, Is.EqualTo(1));
            Assert.That(max, Is.EqualTo(79));
            Assert.That(reader.CanSplit(true, 0), Is.True);
            Assert.That(definition.Horizontal, Is.SameAs(horizontal));
            Assert.That(definition.Horizontal[0].End, Is.EqualTo(0.123f));
            Assert.That(notifications, Is.Zero);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void BothEdgeDistancesAndDraggingReachTheSameCut(bool columns)
        {
            var length = edits.SourceLength(columns);
            Assert.That(edits.MoveCutPixels(columns, 0, 12), Is.True);
            Assert.That(edits.CutDistance(columns, 0), Is.EqualTo(12));
            Assert.That(edits.CutDistance(columns, 0, true), Is.EqualTo(length - 12));
            edits.MoveCutPixels(columns, 0, length - 14, true);
            Assert.That(edits.CutDistance(columns, 0), Is.EqualTo(14));
            edits.MoveCut(columns, 0, 0.17f);
            Assert.That(edits.CutDistance(columns, 0), Is.EqualTo(Mathf.RoundToInt(length * 0.17f)));
        }

        [TestCase(-20, 1)]
        [TestCase(999, 79)]
        public void MovingACutRespectsNeighborsAndPreservesOtherBands(int distance, int expected)
        {
            var vertical = definition.Vertical;
            edits.MoveCutPixels(true, 0, distance);
            Assert.That(edits.CutDistance(true, 0), Is.EqualTo(expected));
            Assert.That(definition.Horizontal[0].Mode, Is.EqualTo(SliceMode.Fixed));
            Assert.That(definition.Horizontal[1].End, Is.EqualTo(0.8f));
            Assert.That(definition.Horizontal[1].Mode, Is.EqualTo(SliceMode.Tile));
            Assert.That(definition.Vertical, Is.SameAs(vertical));
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void InvalidPointerPositionsDoNotMutate(float value)
        {
            var horizontal = definition.Horizontal;
            Assert.That(edits.MoveCut(true, 0, value), Is.False);
            Assert.That(definition.Horizontal, Is.SameAs(horizontal));
        }

        [Test]
        public void NoOpEditsDoNotNotifyConsumers()
        {
            var notifications = 0;
            definition.Changed += () => notifications++;
            Assert.That(edits.MoveCutPixels(true, 0, 20), Is.False);
            Assert.That(edits.MoveCut(true, -1, 0.5f), Is.False);
            Assert.That(edits.MoveCut(true, 2, 0.5f), Is.False);
            Assert.That(edits.ApplyGrid(3, 3), Is.False);
            Assert.That(edits.SetMode(true, 0, SliceMode.Fixed), Is.False);
            Assert.That(notifications, Is.Zero);
        }

        [Test]
        public void AOnePixelBandCannotBeSplitOrMovedAcrossItsNeighbor()
        {
            definition.SetAxis(true, new SliceAxis(new SliceBand(0.01f, SliceMode.Fixed),
                new SliceBand(0.02f, SliceMode.Stretch), new SliceBand(1, SliceMode.Tile)));
            var horizontal = definition.Horizontal;
            Assert.That(edits.CanSplit(true, 0), Is.False);
            Assert.Throws<ArgumentException>(() => edits.Split(true, 0));
            Assert.That(edits.MoveCutPixels(true, 0, 80), Is.False);
            Assert.That(definition.Horizontal, Is.SameAs(horizontal));
        }

        [TestCase(0, 2)]
        [TestCase(101, 1)]
        [TestCase(1, 61)]
        [TestCase(200, 200)]
        [TestCase(int.MaxValue, int.MaxValue)]
        public void InvalidGridsAreRejectedWithoutReplacingEitherAxis(int columns, int rows)
        {
            var horizontal = definition.Horizontal;
            var vertical = definition.Vertical;
            Assert.That(edits.GetGridProblem(columns, rows), Is.Not.Null);
            Assert.Throws<ArgumentException>(() => edits.ApplyGrid(columns, rows));
            Assert.That(definition.Horizontal, Is.SameAs(horizontal));
            Assert.That(definition.Vertical, Is.SameAs(vertical));
        }

        [Test]
        public void RectangularGridChangesPreserveTheUnchangedAxis()
        {
            var vertical = definition.Vertical;
            edits.ApplyGrid(7, 3);
            Assert.That(definition.Vertical, Is.SameAs(vertical));
            for (var i = 0; i < definition.Horizontal.Count; i++)
            {
                Assert.That(definition.Horizontal[i].End * 100, Is.EqualTo(Mathf.RoundToInt((i + 1f) * 100 / 7)).Within(0.0001f));
                Assert.That(definition.Horizontal[i].Mode, Is.EqualTo(i % 2 == 0 ? SliceMode.Fixed : SliceMode.Stretch));
            }
        }

        [Test]
        public void PresetsResetModesEvenWhenTheGridDimensionsAlreadyMatch()
        {
            edits.Preset(3);
            Assert.That(definition.Horizontal[0].End, Is.EqualTo(0.33f));
            Assert.That(definition.Horizontal[1].Mode, Is.EqualTo(SliceMode.Stretch));
            Assert.That(definition.Vertical[0].End, Is.EqualTo(20f / 60));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void SplittingAndMergingPreserveTheSelectedModeAndOtherAxis(bool columns)
        {
            var unchanged = columns ? definition.Vertical : definition.Horizontal;
            var original = columns ? definition.Horizontal : definition.Vertical;
            edits.Split(columns, 1);
            var split = columns ? definition.Horizontal : definition.Vertical;
            Assert.That(split.Count, Is.EqualTo(4));
            Assert.That(split[1].Mode, Is.EqualTo(SliceMode.Tile));
            Assert.That(split[2].Mode, Is.EqualTo(SliceMode.Tile));
            Assert.That(split[2].End, Is.EqualTo(original[1].End));
            edits.MergeNext(columns, 1);
            var merged = columns ? definition.Horizontal : definition.Vertical;
            Assert.That(merged.Count, Is.EqualTo(original.Count));
            for (var i = 0; i < merged.Count; i++)
            {
                Assert.That(merged[i].End, Is.EqualTo(original[i].End));
                Assert.That(merged[i].Mode, Is.EqualTo(original[i].Mode));
            }
            Assert.That(columns ? definition.Vertical : definition.Horizontal, Is.SameAs(unchanged));
        }

        [Test]
        public void ModeChangesPreserveFractionalCuts()
        {
            definition.SetAxis(true, Axis(0.123f, 0.805f));
            edits.SetMode(true, 0, SliceMode.Stretch);
            Assert.That(definition.Horizontal[0].End, Is.EqualTo(0.123f));
            Assert.That(definition.Horizontal[1].End, Is.EqualTo(0.805f));
            Assert.That(definition.Horizontal[0].Mode, Is.EqualTo(SliceMode.Stretch));
        }

        [Test]
        public void EditorBorderImportRoundsPixelsWhileRuntimeImportPreservesFractions()
        {
            edits.UseSpriteBorders();
            Assert.That(definition.Horizontal[0].End * 100, Is.EqualTo(10).Within(0.0001f));
            Assert.That(definition.Horizontal[1].End * 100, Is.EqualTo(79).Within(0.0001f));
            Assert.That(definition.Vertical[0].End * 60, Is.EqualTo(6).Within(0.0001f));
            Assert.That(definition.Vertical[1].End * 60, Is.EqualTo(52).Within(0.0001f));
            definition.UseSpriteBorders();
            Assert.That(definition.Horizontal[0].End * 100, Is.EqualTo(10.4f).Within(0.0001f));
            Assert.That(definition.Horizontal[1].End * 100, Is.EqualTo(79.4f).Within(0.0001f));
        }

        private static SliceAxis Axis(float first, float second) => new SliceAxis(
            new SliceBand(first, SliceMode.Fixed), new SliceBand(second, SliceMode.Tile), new SliceBand(1, SliceMode.Stretch));
    }
}
