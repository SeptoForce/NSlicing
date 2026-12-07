using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace SeptoForce.NSlicing.Editor
{
    [CustomEditor(typeof(NSliceDefinition))]
    internal sealed class NSliceDefinitionEditor : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            root.Add(new PropertyField(serializedObject.FindProperty("sprite")));
            root.Add(new Button(() => NSliceEditorWindow.Open((NSliceDefinition)target)) { text = "Open visual slice editor" });
            root.Add(new HelpBox("Slice positions and modes live in the visual editor. Double-click this asset to open it.", HelpBoxMessageType.Info));
            return root;
        }
    }

    [CustomEditor(typeof(NSliceModifier)), CanEditMultipleObjects]
    internal sealed class NSliceModifierEditor : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            root.Add(new PropertyField(serializedObject.FindProperty("definition")));
            root.Add(new PropertyField(serializedObject.FindProperty("quadLimit")));
            root.Add(new Button(() =>
            {
                var modifier = (NSliceModifier)target;
                if (modifier.Definition)
                    NSliceEditorWindow.Open(modifier.Definition);
            }) { text = "Edit slicing" });
            root.Add(new Button(() =>
            {
                foreach (var item in targets)
                {
                    var modifier = (NSliceModifier)item;
                    if (!modifier.Definition)
                        continue;
                    var image = modifier.GetComponent<UnityEngine.UI.Image>();
                    Undo.RecordObject(image, "Use definition sprite");
                    image.sprite = modifier.Definition.Sprite;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(image);
                    EditorUtility.SetDirty(image);
                }
            }) { text = "Use definition sprite" });
            root.Add(new HelpBox("Sprite, tint, material, raycasts, and native size stay on Image. Place N-Slicing above other mesh effects such as Shadow and Outline.", HelpBoxMessageType.Info));
            var help = new HelpBox("", HelpBoxMessageType.Info);
            root.Add(help);
            root.schedule.Execute(() =>
            {
                if (!target)
                    return;
                var modifier = (NSliceModifier)target;
                var problem = modifier.GetProblem();
                if (problem == null && modifier.GridExceedsBudget)
                    problem = "The base grid exceeds the quad limit. Increase the budget or remove cuts.";
                else if (problem == null && modifier.EffectiveTileScale > 1.0001f)
                    problem = $"Tile size increased ×{modifier.EffectiveTileScale:0.##} to stay within the mesh budget.";
                help.text = !modifier.isActiveAndEnabled ? "Disabled. Image renders normally." :
                    problem ?? $"{modifier.GeneratedQuads} quads · {modifier.GeneratedVertices} vertices.";
                help.messageType = modifier.isActiveAndEnabled && problem != null ? HelpBoxMessageType.Warning : HelpBoxMessageType.Info;
            }).Every(400);
            return root;
        }
    }

    [CustomEditor(typeof(NSliceImage)), CanEditMultipleObjects]
    internal sealed class NSliceImageEditor : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            root.Add(new PropertyField(serializedObject.FindProperty("definition")));
            root.Add(new Button(() =>
            {
                var image = (NSliceImage)target;
                if (image.Definition)
                    NSliceEditorWindow.Open(image.Definition);
            }) { text = "Edit slicing" });
            root.Add(new PropertyField(serializedObject.FindProperty("m_Color"), "Tint"));
            root.Add(new PropertyField(serializedObject.FindProperty("m_Material")));
            root.Add(new PropertyField(serializedObject.FindProperty("m_RaycastTarget")));
            root.Add(new PropertyField(serializedObject.FindProperty("m_RaycastPadding")));
            root.Add(new PropertyField(serializedObject.FindProperty("m_Maskable")));
            root.Add(new PropertyField(serializedObject.FindProperty("m_PixelsPerUnitMultiplier")));
            root.Add(new PropertyField(serializedObject.FindProperty("quadLimit")));
            root.Add(new Button(() =>
            {
                foreach (var item in targets)
                {
                    var image = (NSliceImage)item;
                    Undo.RecordObject(image.rectTransform, "Set native size");
                    image.SetNativeSize();
                }
            }) { text = "Set native size" });
            var help = new HelpBox("", HelpBoxMessageType.Info);
            root.Add(help);
            root.schedule.Execute(() =>
            {
                if (!target)
                    return;
                var image = (NSliceImage)target;
                var problem = image.Definition ? image.Definition.GetProblem() : "Assign an N-Slice Definition.";
                if (image.GridExceedsBudget)
                    problem = "The base grid exceeds the quad limit. Increase the budget or remove cuts.";
                if (image.EffectiveTileScale > 1.0001f)
                    problem = $"Tile size increased ×{image.EffectiveTileScale:0.##} to stay within the mesh budget.";
                help.text = problem ?? $"{image.GeneratedQuads} quads · {image.GeneratedVertices} vertices. Mesh rebuilds follow uGUI dirty events.";
                help.messageType = problem == null ? HelpBoxMessageType.Info : HelpBoxMessageType.Warning;
            }).Every(400);
            return root;
        }
    }
}
