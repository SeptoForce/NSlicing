using System;
using System.Reflection;
using SeptoForce.NSlicing.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace SeptoForce.NSlicing.Tests
{
    public sealed class NSliceEditorTests
    {
        private string folder;
        private Texture2D texture;
        private Sprite sprite;
        private Sprite otherSprite;
        private NSliceDefinition first;
        private NSliceDefinition second;
        private NSliceEditorWindow window;

        [SetUp]
        public void SetUp()
        {
            var name = "NSlicingEditorTests_" + Guid.NewGuid().ToString("N");
            folder = "Assets/" + name;
            AssetDatabase.CreateFolder("Assets", name);
            texture = new Texture2D(100, 100);
            AssetDatabase.CreateAsset(texture, folder + "/Texture.asset");
            sprite = Sprite.Create(texture, new Rect(0, 0, 100, 100), Vector2.one * 0.5f);
            sprite.name = "First sprite";
            otherSprite = Sprite.Create(texture, new Rect(0, 0, 50, 100), Vector2.one * 0.5f);
            otherSprite.name = "Other sprite";
            AssetDatabase.AddObjectToAsset(sprite, texture);
            AssetDatabase.AddObjectToAsset(otherSprite, texture);
            first = CreateDefinition("First", sprite);
            second = CreateDefinition("Second", sprite);
            CreateDefinition("Other", otherSprite);
            window = ScriptableObject.CreateInstance<NSliceEditorWindow>();
            window.ShowUtility();
            window.CreateGUI();
            Invoke("SetDefinition", first);
        }

        [TearDown]
        public void TearDown()
        {
            if (window)
                Object.DestroyImmediate(window);
            if (first)
                Undo.ClearUndo(first);
            if (second)
                Undo.ClearUndo(second);
            if (!string.IsNullOrEmpty(folder))
                AssetDatabase.DeleteAsset(folder);
        }

        [Test]
        public void BordersMeasureInwardFromTheirOwnSpriteEdgesAndSupportUndo()
        {
            var axis = new SliceAxis(new SliceBand(0.1f, SliceMode.Fixed), new SliceBand(0.8f, SliceMode.Stretch), new SliceBand(1, SliceMode.Fixed));
            first.Configure(sprite, axis, axis);
            Invoke("SetDefinition", first);
            var left = window.rootVisualElement.Q<IntegerField>("borderLeft");
            var right = window.rootVisualElement.Q<IntegerField>("borderRight");
            var top = window.rootVisualElement.Q<IntegerField>("borderTop");
            var bottom = window.rootVisualElement.Q<IntegerField>("borderBottom");
            Assert.That(right.value, Is.EqualTo(20).Within(0.001f));
            Assert.That(top.value, Is.EqualTo(20).Within(0.001f));
            Undo.IncrementCurrentGroup();
            left.value = 12;
            right.value = 25;
            top.value = 35;
            bottom.value = 18;
            Undo.FlushUndoRecordObjects();
            Assert.That(first.Horizontal[0].End, Is.EqualTo(0.12f).Within(0.001f));
            Assert.That(first.Horizontal[1].End, Is.EqualTo(0.75f).Within(0.001f));
            Assert.That(first.Vertical[0].End, Is.EqualTo(0.18f).Within(0.001f));
            Assert.That(first.Vertical[1].End, Is.EqualTo(0.65f).Within(0.001f));
            Assert.That(window.rootVisualElement.Q<IntegerField>("borderRight"), Is.SameAs(right));
            Undo.PerformUndo();
            Assert.That(first.Horizontal[0].End, Is.EqualTo(0.1f).Within(0.001f));
            Assert.That(window.rootVisualElement.Q<IntegerField>("borderRight").value, Is.EqualTo(20).Within(0.001f));
        }

        [Test]
        public void SharedCutSynchronizesOpposingBordersWhileScrubbing()
        {
            var left = window.rootVisualElement.Q<IntegerField>("borderLeft");
            var right = window.rootVisualElement.Q<IntegerField>("borderRight");
            Assert.That(left.value + right.value, Is.EqualTo(100).Within(0.001f));
            var start = right.value;
            right.StartDragging();
            try
            {
                for (var i = 0; i < 3; i++)
                {
                    var previous = right.value;
                    right.ApplyInputDeviceDelta(new Vector3(5, 0, 0), DeltaSpeed.Normal, start);
                    Assert.That(right.value, Is.GreaterThan(previous));
                    Assert.That(left.value + right.value, Is.EqualTo(100).Within(0.001f));
                    Assert.That(first.Horizontal[0].End * 100, Is.EqualTo(left.value).Within(0.001f));
                    Assert.That(window.rootVisualElement.Q<IntegerField>("borderRight"), Is.SameAs(right));
                }
            }
            finally { right.StopDragging(); }
        }

        [Test]
        public void RecycledCutListFieldEditsItsNewBoundaryAndSynchronizesBorder()
        {
            Invoke("ApplyGrid", 5, 5);
            Invoke("SetDefinition", first);
            foreach (var columns in new[] { true, false })
            {
                var list = window.rootVisualElement.Q<ListView>(columns ? "verticalCuts" : "horizontalCuts");
                var pair = list.makeItem();
                window.rootVisualElement.Add(pair);
                list.bindItem(pair, 0);
                list.unbindItem(pair, 0);
                list.bindItem(pair, 3);
                var near = (IntegerField)pair.ElementAt(1);
                var far = (IntegerField)pair.ElementAt(2);
                near.value = 75;
                Assert.That(far.value, Is.EqualTo(25).Within(0.001f));
                far.value = 30;
                Assert.That(near.value, Is.EqualTo(70).Within(0.001f));
                var axis = columns ? first.Horizontal : first.Vertical;
                Assert.That(axis[0].End, Is.EqualTo(0.2f).Within(0.001f));
                Assert.That(axis[3].End, Is.EqualTo(0.7f).Within(0.001f));
                Assert.That(window.rootVisualElement.Q<IntegerField>(columns ? "borderRight" : "borderTop").value,
                    Is.EqualTo(30).Within(0.001f));
                var start = far.value;
                far.StartDragging();
                try
                {
                    far.ApplyInputDeviceDelta(new Vector3(5, 0, 0), DeltaSpeed.Normal, start);
                    Assert.That(far.value, Is.GreaterThan(start));
                    Assert.That(near.value + far.value, Is.EqualTo(100).Within(0.001f));
                    Assert.That(pair.ElementAt(2), Is.SameAs(far));
                }
                finally { far.StopDragging(); }
            }
            var source = typeof(NSliceEditorWindow).GetField("source", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
            var selected = source.GetType().GetField("highlightedCut", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(source);
            Assert.That(selected, Is.EqualTo(3));
        }

        [Test]
        public void SingleBandDisablesBordersAndLargeCutListsStayVirtualized()
        {
            first.Configure(sprite, new SliceAxis(), new SliceAxis());
            Invoke("SetDefinition", first);
            foreach (var name in new[] { "borderLeft", "borderRight", "borderTop", "borderBottom" })
                Assert.That(window.rootVisualElement.Q<IntegerField>(name).enabledSelf, Is.False);
            var bands = new SliceBand[16000];
            for (var i = 0; i < bands.Length; i++)
                bands[i] = new SliceBand((i + 1f) / bands.Length, SliceMode.Stretch);
            first.Configure(sprite, new SliceAxis(bands), new SliceAxis());
            Invoke("SetDefinition", first);
            var list = window.rootVisualElement.Q<ListView>("verticalCuts");
            Assert.That(list.itemsSource.Count, Is.EqualTo(15999));
            Assert.That(list.virtualizationMethod, Is.EqualTo(CollectionVirtualizationMethod.FixedHeight));
            Assert.That(window.rootVisualElement.Query<IntegerField>().ToList().Count, Is.LessThan(40));
        }

        [Test]
        public void PickerFiltersBySpriteAndSwitchesWithoutChangingAssets()
        {
            var picker = window.rootVisualElement.Q<DropdownField>("variantPicker");
            Assert.That(picker.choices, Is.EquivalentTo(new[] { folder + "/First.asset", folder + "/Second.asset" }));
            picker.value = folder + "/Second.asset";
            Assert.That(window.rootVisualElement.Q<ObjectField>("definitionPicker").value, Is.SameAs(second));
            Assert.That(first.Sprite, Is.SameAs(sprite));
            Assert.That(first.Horizontal[0].End, Is.EqualTo(0.2f));
            window.rootVisualElement.Q<ObjectField>("spritePicker").value = otherSprite;
            Assert.That(picker.choices, Is.EqualTo(new[] { folder + "/Other.asset" }));
            Assert.That(first.Sprite, Is.SameAs(sprite));
            Assert.That(second.Sprite, Is.SameAs(sprite));
        }

        [Test]
        public void SpriteWithoutDefinitionsHasAnEmptyPicker()
        {
            var empty = Sprite.Create(texture, new Rect(0, 0, 25, 25), Vector2.zero);
            try
            {
                window.rootVisualElement.Q<ObjectField>("spritePicker").value = empty;
                Assert.That(window.rootVisualElement.Q<DropdownField>("variantPicker").choices, Is.Empty);
                Assert.That(window.rootVisualElement.Q<DropdownField>("variantPicker").enabledSelf, Is.False);
                Assert.That(window.rootVisualElement.Q<ObjectField>("definitionPicker").value, Is.Null);
                Assert.That(window.rootVisualElement.Q<Button>("duplicateDefinition").enabledSelf, Is.False);
            }
            finally { Object.DestroyImmediate(empty); }
        }

        [Test]
        public void PickerRefreshesForAddedAndRemovedDefinitions()
        {
            var added = CreateDefinition("Added", sprite);
            Invoke("ProjectChanged");
            Assert.That(window.rootVisualElement.Q<DropdownField>("variantPicker").choices, Does.Contain(AssetDatabase.GetAssetPath(added)));
            AssetDatabase.DeleteAsset(folder + "/Added.asset");
            Invoke("ProjectChanged");
            Assert.That(window.rootVisualElement.Q<DropdownField>("variantPicker").choices, Has.Count.EqualTo(2));
        }

        [Test]
        public void RecreatingTheWindowRestoresVariantsAndSelection()
        {
            Invoke("SetDefinition", second);
            window.CreateGUI();
            var picker = window.rootVisualElement.Q<DropdownField>("variantPicker");
            Assert.That(picker.choices, Has.Count.EqualTo(2));
            Assert.That(picker.value, Is.EqualTo(folder + "/Second.asset"));
            Assert.That(window.rootVisualElement.Q<ObjectField>("definitionPicker").value, Is.SameAs(second));
        }

        [Test]
        public void SwitchingCachedVariantsAndMovingCutsReusePickerChoices()
        {
            var picker = window.rootVisualElement.Q<DropdownField>("variantPicker");
            var choices = picker.choices;
            Invoke("SetDefinition", second);
            Invoke("MoveCut", true, 0, 0.3f);
            Assert.That(picker.choices, Is.SameAs(choices));
            Assert.That(second.Horizontal[0].End, Is.EqualTo(0.3f).Within(0.001f));
        }

        [Test]
        public void DuplicatePreservesOriginalAndHasIndependentSliceSettings()
        {
            var method = typeof(NSliceEditorWindow).GetMethod("CreateVariant", BindingFlags.Static | BindingFlags.NonPublic);
            var copy = (NSliceDefinition)method.Invoke(null, new object[] { first, folder + "/First.asset" });
            Assert.That(AssetDatabase.LoadAssetAtPath<NSliceDefinition>(folder + "/First.asset"), Is.SameAs(first));
            Assert.That(AssetDatabase.GetAssetPath(copy), Is.Not.EqualTo(AssetDatabase.GetAssetPath(first)));
            Assert.That(copy.Sprite, Is.SameAs(first.Sprite));
            Assert.That(copy.Horizontal[0].End, Is.EqualTo(first.Horizontal[0].End));
            Assert.That(copy.Horizontal[1].Mode, Is.EqualTo(SliceMode.Tile));
            copy.SetAxis(true, new SliceAxis());
            Assert.That(first.Horizontal.Count, Is.EqualTo(2));
            Assert.That(first.Horizontal[1].Mode, Is.EqualTo(SliceMode.Tile));
        }

        [Test]
        public void GridFieldsDoNotMutateUntilAppliedAndRejectOversizedInput()
        {
            var columns = window.rootVisualElement.Q<IntegerField>("gridColumns");
            var rows = window.rootVisualElement.Q<IntegerField>("gridRows");
            var apply = window.rootVisualElement.Q<Button>("applyGrid");
            Assert.That(apply.enabledSelf, Is.False);
            columns.value = 4;
            rows.value = 7;
            Assert.That(first.Horizontal.Count, Is.EqualTo(2));
            Assert.That(first.Vertical.Count, Is.EqualTo(2));
            Assert.That(apply.enabledSelf, Is.True);
            rows.value = 0;
            Assert.That(apply.enabledSelf, Is.False);
            columns.value = int.MaxValue;
            rows.value = int.MaxValue;
            Assert.That(apply.enabledSelf, Is.False);
            var error = Assert.Throws<TargetInvocationException>(() => Invoke("ApplyGrid", int.MaxValue, int.MaxValue));
            Assert.That(error.InnerException, Is.TypeOf<ArgumentException>());
            Assert.That(first.Horizontal.Count, Is.EqualTo(2));
        }

        [Test]
        public void ApplyingRectangularGridPreservesUnchangedAxisAndSupportsUndo()
        {
            var rows = first.Vertical;
            Undo.IncrementCurrentGroup();
            Invoke("Edit", "Apply slice grid dimensions", (Action)(() => Invoke("ApplyGrid", 4, 2)), true);
            Undo.FlushUndoRecordObjects();
            Assert.That(first.Horizontal.Count, Is.EqualTo(4));
            Assert.That(first.Horizontal[2].End, Is.EqualTo(0.75f));
            Assert.That(first.Vertical, Is.SameAs(rows));
            Undo.PerformUndo();
            Assert.That(first.Horizontal.Count, Is.EqualTo(2));
            Assert.That(first.Horizontal[0].End, Is.EqualTo(0.2f));
            Assert.That(first.Horizontal[1].Mode, Is.EqualTo(SliceMode.Tile));
            Assert.That(first.Vertical[0].End, Is.EqualTo(0.2f));
            Undo.PerformRedo();
            Assert.That(first.Horizontal.Count, Is.EqualTo(4));
            Invoke("ApplyGrid", 4, 7);
            Assert.That(first.Vertical.Count, Is.EqualTo(7));
            Assert.That(first.Vertical[6].End, Is.EqualTo(1));
        }

        private NSliceDefinition CreateDefinition(string name, Sprite source)
        {
            var data = ScriptableObject.CreateInstance<NSliceDefinition>();
            data.Configure(source, new SliceAxis(new SliceBand(0.2f, SliceMode.Fixed), new SliceBand(1, SliceMode.Tile)),
                new SliceAxis(new SliceBand(0.2f, SliceMode.Fixed), new SliceBand(1, SliceMode.Stretch)));
            AssetDatabase.CreateAsset(data, folder + "/" + name + ".asset");
            return data;
        }

        private object Invoke(string name, params object[] args) =>
            typeof(NSliceEditorWindow).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, args);
    }
}
