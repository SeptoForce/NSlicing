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
