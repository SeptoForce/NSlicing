using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Scripting.APIUpdating;

namespace SeptoForce.NSlicing.Editor
{
    [MovedFrom(true, sourceNamespace: "Franko.NSlicing.Editor", sourceAssembly: "Franko.NSlicing.Editor")]
    public sealed class NSliceEditorWindow : EditorWindow
    {
        internal const string StylePath = "Packages/com.septoforce.nslicing/Editor/NSliceEditor.uss";

        [SerializeField] private NSliceDefinition definition;
        [SerializeField] private Vector2 previewSize = new Vector2(480, 240);
        [SerializeField] private int column;
        [SerializeField] private int row;
        [SerializeField] private Sprite selectedSprite;
        [SerializeField] private bool allCutsExpanded = true;
        private readonly List<NSliceDefinition> variants = new List<NSliceDefinition>();
        private List<string> variantChoices = new List<string>();
        private Sprite listedSprite;
        private bool variantsLoaded;
        private ObjectField spritePicker;
        private ObjectField definitionPicker;
        private DropdownField variantPicker;
        private Button duplicate;
        private NSliceDefinition subscribed;
        private NSliceEditing edits;
        private NSliceCanvas source;
        private NSliceCanvas preview;
        private VisualElement settings;
        private Label status;
        private readonly List<CutField> cutFields = new List<CutField>();
        private Button splitColumn;
        private Button splitRow;

        private sealed class CutField : IntegerField
        {
            public bool Columns;
            public int Cut = -1;
            public bool FromFarEdge;
        }

        [MenuItem("Window/UI/N-Slicing")]
        public static void OpenWindow() => GetWindow<NSliceEditorWindow>("N-Slicing");

        public static void Open(NSliceDefinition data)
        {
            var window = GetWindow<NSliceEditorWindow>("N-Slicing");
            window.SetDefinition(data);
        }

        [OnOpenAsset]
#if UNITY_6000_4_OR_NEWER
        private static bool OpenAsset(EntityId instanceId, int line)
#else
        private static bool OpenAsset(int instanceId, int line)
#endif
        {
#if UNITY_6000_4_OR_NEWER
            var data = EditorUtility.EntityIdToObject(instanceId) as NSliceDefinition;
#else
            var data = EditorUtility.InstanceIDToObject(instanceId) as NSliceDefinition;
#endif
            if (!data)
                return false;
            Open(data);
            return true;
        }

        public void CreateGUI()
        {
            minSize = new Vector2(760, 660);
            var root = rootVisualElement;
            root.Clear();
            root.AddToClassList("ns-root");
            root.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(StylePath));
            var toolbar = new VisualElement();
            toolbar.AddToClassList("ns-toolbar");
            spritePicker = new ObjectField("Browse sprite") { name = "spritePicker", objectType = typeof(Sprite), allowSceneObjects = false };
            spritePicker.RegisterValueChangedCallback(evt =>
            {
                selectedSprite = evt.newValue as Sprite;
                RefreshVariants(definition);
            });
            toolbar.Add(spritePicker);
            toolbar.Add(new Button(CreateDefinition) { text = "New" });
            duplicate = new Button(DuplicateDefinition) { text = "Duplicate", name = "duplicateDefinition" };
            toolbar.Add(duplicate);
            toolbar.Add(new Button(() => { if (definition) AssetDatabase.SaveAssetIfDirty(definition); }) { text = "Save" });
            root.Add(toolbar);
            var assets = new VisualElement();
            assets.AddToClassList("ns-assets");
            definitionPicker = new ObjectField("Definition") { name = "definitionPicker", objectType = typeof(NSliceDefinition), allowSceneObjects = false };
            definitionPicker.RegisterValueChangedCallback(evt => SetDefinition(evt.newValue as NSliceDefinition));
            assets.Add(definitionPicker);
            variantPicker = new DropdownField("Sprite variants") { name = "variantPicker", choices = variantChoices };
            variantPicker.RegisterValueChangedCallback(_ =>
            {
                if (variantPicker.index >= 0 && variantPicker.index < variants.Count)
                    SelectDefinition(variants[variantPicker.index]);
            });
            assets.Add(variantPicker);
            root.Add(assets);
            var workspace = new VisualElement();
            workspace.AddToClassList("ns-workspace");
            var views = new VisualElement();
            views.AddToClassList("ns-views");
            views.Add(new Label("Source · drag cuts or click a region") { name = "sourceTitle" });
            source = new NSliceCanvas(true);
            source.SelectCell = (x, y) => { column = x; row = y; RebuildSettings(); Refresh(); };
            source.MoveCut = MoveCut;
            views.Add(source);
            views.Add(new Label("Resize preview · actual runtime mesh"));
            preview = new NSliceCanvas(false);
            views.Add(preview);
            var sizes = new VisualElement();
            sizes.AddToClassList("ns-size");
            previewSize = new Vector2(Mathf.Clamp(Mathf.RoundToInt(previewSize.x), 1, 16384),
                Mathf.Clamp(Mathf.RoundToInt(previewSize.y), 1, 16384));
            var width = new IntegerField("Width") { value = Mathf.RoundToInt(previewSize.x) };
            var height = new IntegerField("Height") { value = Mathf.RoundToInt(previewSize.y) };
            width.RegisterValueChangedCallback(evt => { previewSize.x = Mathf.Clamp(evt.newValue, 1, 16384); width.SetValueWithoutNotify((int)previewSize.x); Refresh(); });
            height.RegisterValueChangedCallback(evt => { previewSize.y = Mathf.Clamp(evt.newValue, 1, 16384); height.SetValueWithoutNotify((int)previewSize.y); Refresh(); });
            sizes.Add(width);
            sizes.Add(height);
            views.Add(sizes);
            status = new Label();
            status.AddToClassList("ns-status");
            views.Add(status);
            settings = new ScrollView();
            settings.AddToClassList("ns-sidebar");
            workspace.Add(views);
            workspace.Add(settings);
            root.Add(workspace);
            if (!selectedSprite && !definition)
                selectedSprite = GetSelectedSprite();
            SetDefinition(definition);
        }

        private void SetDefinition(NSliceDefinition value)
        {
            if (value)
                selectedSprite = value.Sprite;
            if (variantPicker == null)
            {
                definition = value;
                return;
            }
            if (variantsLoaded && listedSprite == selectedSprite && (!value || variants.Contains(value)))
            {
                SelectDefinition(value);
                return;
            }
            RefreshVariants(value);
        }

        private void RefreshVariants(NSliceDefinition preferred)
        {
            if (variantPicker == null)
                return;
            listedSprite = selectedSprite;
            variantsLoaded = true;
            variants.Clear();
            if (selectedSprite)
            {
                var guids = AssetDatabase.FindAssets("t:NSliceDefinition");
                foreach (var guid in guids)
                {
                    var data = AssetDatabase.LoadAssetAtPath<NSliceDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                    if (data && data.Sprite == selectedSprite)
                        variants.Add(data);
                }
                variants.Sort((a, b) => string.Compare(AssetDatabase.GetAssetPath(a), AssetDatabase.GetAssetPath(b), StringComparison.Ordinal));
            }
            if (preferred && preferred.Sprite == selectedSprite && !variants.Contains(preferred))
                variants.Add(preferred);
            var choices = new List<string>(variants.Count);
            foreach (var data in variants)
            {
                var path = AssetDatabase.GetAssetPath(data);
                choices.Add(string.IsNullOrEmpty(path) ? data.name : path);
            }
            variantChoices = choices;
            variantPicker.choices = variantChoices;
            SelectDefinition(preferred && variants.Contains(preferred) ? preferred : variants.Count > 0 ? variants[0] : null);
        }

        private void SelectDefinition(NSliceDefinition value)
        {
            if (subscribed)
                subscribed.Changed -= Refresh;
            definition = subscribed = value;
            edits = value ? new NSliceEditing(value) : null;
            if (subscribed)
                subscribed.Changed += Refresh;
            spritePicker?.SetValueWithoutNotify(selectedSprite);
            definitionPicker?.SetValueWithoutNotify(value);
            variantPicker?.SetEnabled(variants.Count > 0);
            variantPicker?.SetValueWithoutNotify(value && variants.Contains(value) ? variantPicker.choices[variants.IndexOf(value)] : "No definitions for this sprite");
            duplicate?.SetEnabled(value);
            RebuildSettings();
            Refresh();
        }

        private void OnEnable()
        {
            Undo.undoRedoPerformed += UndoRedo;
            EditorApplication.projectChanged += ProjectChanged;
        }

        private void ProjectChanged()
        {
            if (definition)
                selectedSprite = definition.Sprite;
            RefreshVariants(definition);
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= UndoRedo;
            EditorApplication.projectChanged -= ProjectChanged;
            if (subscribed)
                subscribed.Changed -= Refresh;
        }

        private void UndoRedo()
        {
            SetDefinition(definition);
        }

        private void Refresh()
        {
            if (source == null)
                return;
            if (definition)
            {
                column = Mathf.Clamp(column, 0, definition.Horizontal.Count - 1);
                row = Mathf.Clamp(row, 0, definition.Vertical.Count - 1);
                RefreshCutFields();
                splitColumn?.SetEnabled(edits.CanSplit(true, column));
                splitRow?.SetEnabled(edits.CanSplit(false, row));
            }
            source.SetData(definition, previewSize, column, row);
            preview.SetData(definition, previewSize, column, row);
            status.text = preview.GetStatistics();
        }

        private void RebuildSettings()
        {
            if (settings == null)
                return;
            settings.Clear();
            cutFields.Clear();
            splitColumn = splitRow = null;
            source?.HighlightCut(true, -1);
            if (!definition)
            {
                settings.Add(new HelpBox("Choose a sprite to browse its definitions, or click New to create one for that sprite.", HelpBoxMessageType.Info));
                return;
            }
            var sprite = new ObjectField("Definition sprite") { objectType = typeof(Sprite), allowSceneObjects = false, value = definition.Sprite,
                tooltip = "Changes the artwork used to author and preview this definition. Standard Images keep their own Source Image. Browse sprite only switches the editor selection." };
            sprite.RegisterValueChangedCallback(evt =>
            {
                Edit("Change slice sprite", () => definition.SetSprite(evt.newValue as Sprite));
                SetDefinition(definition);
            });
            settings.Add(sprite);
            var presets = new VisualElement();
            presets.AddToClassList("ns-actions");
            var three = new Button(() => Preset(3)) { text = "3 × 3" };
            var five = new Button(() => Preset(5)) { text = "5 × 5" };
            three.SetEnabled(edits.GetGridProblem(3, 3) == null);
            five.SetEnabled(edits.GetGridProblem(5, 5) == null);
            presets.Add(three);
            presets.Add(five);
            presets.Add(new Button(() => EditPixels("Use sprite borders", () => edits.UseSpriteBorders(), true)) { text = "Sprite borders" });
            settings.Add(presets);
            AddGridSettings();
            AddBorderSettings();
            if (definition.GetProblem() != null)
                settings.Add(new HelpBox(definition.GetProblem(), HelpBoxMessageType.Warning));
            column = Mathf.Clamp(column, 0, definition.Horizontal.Count - 1);
            row = Mathf.Clamp(row, 0, definition.Vertical.Count - 1);
            settings.Add(Heading($"Selected region · C{column + 1}, R{row + 1}"));
            var columnHint = Help($"Cyan column {column + 1}: horizontal behavior affects all {definition.Vertical.Count} cells.");
            columnHint.AddToClassList("ns-column");
            settings.Add(columnHint);
            var rowHint = Help($"Pink row {row + 1}: vertical behavior affects all {definition.Horizontal.Count} cells. Rows count from the bottom.");
            rowHint.AddToClassList("ns-row");
            settings.Add(rowHint);
            settings.Add(Help("Green: fixed on both axes. Blue: stretched. Amber: tiled. Select a region to edit its column and row."));
            AddAxisSettings(true, column);
            AddAxisSettings(false, row);
            settings.Add(Help("Modes apply to the entire column or row so neighboring regions stay connected. A tiled column repeats horizontally; a tiled row repeats vertically."));
            settings.Add(Heading("Resizing rules"));
            settings.Add(Help("Fixed bands keep their source size. Other bands share remaining space in proportion to source size. Below the fixed minimum, flexible bands collapse and fixed bands shrink together. An entirely fixed axis scales as a whole."));
            settings.Add(Help("Preview sizes use source pixels. In a Canvas, sprite pixels per unit and the Image's pixels-per-unit multiplier control the same scale."));
            settings.Add(Heading("Sample"));
            settings.Add(new Button(NSliceSample.Create) { text = "Create sample scene and artwork" });
        }

        private void RefreshCutFields()
        {
            foreach (var field in cutFields)
                RefreshCutField(field);
        }

        private void RefreshCutField(CutField field)
        {
            var axis = field.Columns ? definition.Horizontal : definition.Vertical;
            if (field.Cut < 0 || field.Cut >= axis.Count - 1)
                return;
            field.SetValueWithoutNotify(edits.CutDistance(field.Columns, field.Cut, field.FromFarEdge));
            edits.GetCutLimits(field.Columns, field.Cut, out var min, out var max);
            field.SetEnabled(min <= max);
        }

        private CutField CreateCutField(string label, bool columns, int cut, bool fromFarEdge = false)
        {
            var field = new CutField { label = label, Columns = columns, Cut = cut, FromFarEdge = fromFarEdge };
            field.AddToClassList("ns-cut-field");
            cutFields.Add(field);
            field.RegisterValueChangedCallback(evt =>
            {
                if (field.Cut < 0)
                    return;
                EditPixels("Move slice cut", () => edits.MoveCutPixels(field.Columns, field.Cut, evt.newValue, field.FromFarEdge));
                RefreshCutFields();
                source.HighlightCut(field.Columns, field.Cut);
            });
            field.RegisterCallback<FocusInEvent>(_ => source.HighlightCut(field.Columns, field.Cut));
            field.RegisterCallback<PointerDownEvent>(_ => source.HighlightCut(field.Columns, field.Cut), TrickleDown.TrickleDown);
            return field;
        }

        private void AddBorderSettings()
        {
            settings.Add(Heading("Outer borders · pixels"));
            settings.Add(Help("Thickness measured inward from each sprite edge. Focus a field to highlight its cut in yellow."));
            var horizontal = new VisualElement();
            horizontal.AddToClassList("ns-border-pair");
            var left = CreateCutField("Left", true, definition.Horizontal.Count > 1 ? 0 : -1);
            left.name = "borderLeft";
            left.tooltip = "Distance from the sprite's left edge to the first vertical cut.";
            var right = CreateCutField("Right", true, definition.Horizontal.Count - 2, true);
            right.name = "borderRight";
            right.tooltip = "Distance from the sprite's right edge to the last vertical cut.";
            horizontal.Add(left);
            horizontal.Add(right);
            settings.Add(horizontal);
            var vertical = new VisualElement();
            vertical.AddToClassList("ns-border-pair");
            var top = CreateCutField("Top", false, definition.Vertical.Count - 2, true);
            top.name = "borderTop";
            top.tooltip = "Distance from the sprite's top edge to the last horizontal cut.";
            var bottom = CreateCutField("Bottom", false, definition.Vertical.Count > 1 ? 0 : -1);
            bottom.name = "borderBottom";
            bottom.tooltip = "Distance from the sprite's bottom edge to the first horizontal cut.";
            vertical.Add(top);
            vertical.Add(bottom);
            settings.Add(vertical);
            left.SetEnabled(definition.Horizontal.Count > 1);
            right.SetEnabled(definition.Horizontal.Count > 1);
            top.SetEnabled(definition.Vertical.Count > 1);
            bottom.SetEnabled(definition.Vertical.Count > 1);
            if (definition.Horizontal.Count == 1 || definition.Vertical.Count == 1)
                settings.Add(Help("An axis needs at least two bands to have a border cut. Split a band or change the grid dimensions to add one."));
            if (definition.Horizontal.Count == 2)
                settings.Add(Help("This grid has one vertical cut, shared by Left and Right."));
            if (definition.Vertical.Count == 2)
                settings.Add(Help("This grid has one horizontal cut, shared by Top and Bottom."));
            var cuts = new Foldout { text = "All cut positions", name = "allCuts", value = allCutsExpanded };
            cuts.RegisterValueChangedCallback(evt => allCutsExpanded = evt.newValue);
            cuts.Add(Help("Each pair measures from opposite sprite edges to the same cut, in pixels. Neighboring cuts limit movement."));
            AddCutList(cuts, true);
            AddCutList(cuts, false);
            settings.Add(cuts);
        }

        private void AddCutList(VisualElement parent, bool columns)
        {
            var axis = columns ? definition.Horizontal : definition.Vertical;
            parent.Add(Heading(columns ? "Vertical cuts · pixels" : "Horizontal cuts · pixels"));
            if (axis.Count < 2)
            {
                parent.Add(Help("No cuts on this axis."));
                return;
            }
            var items = new List<int>(axis.Count - 1);
            for (var i = 0; i < axis.Count - 1; i++)
                items.Add(i);
            var list = new ListView(items, 24,
                () =>
                {
                    var pair = new VisualElement();
                    pair.AddToClassList("ns-cut-row");
                    pair.Add(new Label());
                    pair.Add(CreateCutField(columns ? "Left" : "Bottom", columns, -1));
                    pair.Add(CreateCutField(columns ? "Right" : "Top", columns, -1, true));
                    return pair;
                },
                (element, index) =>
                {
                    ((Label)element.ElementAt(0)).text = (columns ? "X" : "Y") + (index + 1);
                    var near = (CutField)element.ElementAt(1);
                    var far = (CutField)element.ElementAt(2);
                    near.Cut = far.Cut = index;
                    near.name = (columns ? "cutX" : "cutY") + index;
                    far.name = near.name + (columns ? "FromRight" : "FromTop");
                    RefreshCutField(near);
                    RefreshCutField(far);
                })
            {
                name = columns ? "verticalCuts" : "horizontalCuts",
                selectionType = SelectionType.None,
                virtualizationMethod = CollectionVirtualizationMethod.FixedHeight,
                unbindItem = (element, _) =>
                {
                    ((CutField)element.ElementAt(1)).Cut = -1;
                    ((CutField)element.ElementAt(2)).Cut = -1;
                }
            };
            list.AddToClassList("ns-cut-list");
            list.AddToClassList("ns-cut-list-" + Mathf.Min(items.Count, 4));
            parent.Add(list);
        }

        private void AddGridSettings()
        {
            settings.Add(Heading("Grid dimensions"));
            var columns = new IntegerField("Columns") { name = "gridColumns", value = definition.Horizontal.Count, isDelayed = true };
            var rows = new IntegerField("Rows") { name = "gridRows", value = definition.Vertical.Count, isDelayed = true };
            settings.Add(columns);
            settings.Add(rows);
            var warning = Help("");
            var apply = new Button(() => EditPixels("Apply slice grid dimensions", () => edits.ApplyGrid(columns.value, rows.value), true))
                { text = "Apply grid", name = "applyGrid" };
            void UpdateGrid()
            {
                var problem = edits.GetGridProblem(columns.value, rows.value);
                var valid = problem == null;
                var changed = columns.value != definition.Horizontal.Count || rows.value != definition.Vertical.Count;
                apply.SetEnabled(valid && changed);
                warning.text = problem ?? (!changed ?
                    "Enter dimensions, then Apply. Existing cuts stay unchanged until applied." :
                    "Apply resets changed axes to evenly spaced whole-pixel cuts and alternating Fixed / Stretch modes. Unchanged axes are preserved. Undo is available.");
                if (valid && (long)columns.value * rows.value > 4096)
                    warning.text += " This exceeds the default 4096-quad preview budget.";
            }
            columns.RegisterValueChangedCallback(_ => UpdateGrid());
            rows.RegisterValueChangedCallback(_ => UpdateGrid());
            settings.Add(warning);
            settings.Add(apply);
            UpdateGrid();
        }

        private void ApplyGrid(int columns, int rows) => edits.ApplyGrid(columns, rows);

        private void AddAxisSettings(bool columns, int index)
        {
            var axis = columns ? definition.Horizontal : definition.Vertical;
            var heading = Heading(columns ? $"Column {index + 1} / {axis.Count}" : $"Row {index + 1} / {axis.Count}");
            heading.AddToClassList(columns ? "ns-column" : "ns-row");
            settings.Add(heading);
            var mode = new EnumField(columns ? "Horizontal" : "Vertical", axis[index].Mode);
            mode.RegisterValueChangedCallback(evt => EditPixels("Change slice mode", () =>
                edits.SetMode(columns, index, (SliceMode)evt.newValue)));
            settings.Add(mode);
            var buttons = new VisualElement();
            buttons.AddToClassList("ns-actions");
            var split = new Button(() => Split(columns, index)) { text = columns ? "Split column" : "Split row" };
            split.SetEnabled(edits.CanSplit(columns, index));
            split.tooltip = "Add a whole-pixel cut. The band needs room for at least one source pixel on each side.";
            if (columns) splitColumn = split;
            else splitRow = split;
            buttons.Add(split);
            var remove = new Button(() => Remove(columns, index)) { text = "Merge next" };
            remove.SetEnabled(index < axis.Count - 1);
            buttons.Add(remove);
            settings.Add(buttons);
        }

        private void MoveCut(bool columns, int index, float value) =>
            EditPixels("Move slice cut", () => edits.MoveCut(columns, index, value));

        private void Split(bool columns, int index) =>
            EditPixels("Split slice band", () => edits.Split(columns, index), true);

        private void Remove(bool columns, int index) =>
            EditPixels("Merge slice bands", () => edits.MergeNext(columns, index), true);

        private void Preset(int count) =>
            EditPixels("Apply slice grid preset", () => edits.Preset(count), true);

        private void Edit(string label, Action action, bool rebuild = false) => EditPixels(label, () =>
        {
            action();
            return true;
        }, rebuild);

        private void EditPixels(string label, Func<bool> action, bool rebuild = false)
        {
            Undo.RecordObject(definition, label);
            try
            {
                if (!action())
                    return;
            }
            catch (ArgumentException exception)
            {
                ShowNotification(new GUIContent(exception.Message));
                return;
            }
            EditorUtility.SetDirty(definition);
            if (rebuild)
                RebuildSettings();
            Refresh();
        }

        private void CreateDefinition()
        {
            var path = EditorUtility.SaveFilePanelInProject("Create N-Slice Definition", "NSliceDefinition", "asset", "Choose where to store reusable slicing settings.");
            if (string.IsNullOrEmpty(path))
                return;
            var data = CreateInstance<NSliceDefinition>();
            data.SetSprite(selectedSprite);
            new NSliceEditing(data).UseSpriteBorders();
            AssetDatabase.CreateAsset(data, AssetDatabase.GenerateUniqueAssetPath(path));
            SetDefinition(data);
            Selection.activeObject = data;
        }

        private void DuplicateDefinition()
        {
            if (!definition)
                return;
            var path = EditorUtility.SaveFilePanelInProject("Duplicate N-Slice Definition", definition.name + " Variant", "asset",
                "Choose where to store the independent variation.");
            if (string.IsNullOrEmpty(path))
                return;
            var copy = CreateVariant(definition, path);
            SetDefinition(copy);
            Selection.activeObject = copy;
        }

        private static NSliceDefinition CreateVariant(NSliceDefinition original, string path)
        {
            path = AssetDatabase.GenerateUniqueAssetPath(path);
            var copy = Instantiate(original);
            copy.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(copy, path);
            return copy;
        }

        private static Sprite GetSelectedSprite()
        {
            if (Selection.activeObject is Sprite sprite)
                return sprite;
            return Selection.activeObject is Texture2D ?
                AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GetAssetPath(Selection.activeObject)) : null;
        }

        private static Label Heading(string text)
        {
            var label = new Label(text);
            label.AddToClassList("ns-heading");
            return label;
        }

        private static Label Help(string text)
        {
            var label = new Label(text);
            label.AddToClassList("ns-help");
            return label;
        }
    }
}
