using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

[CustomEditor(typeof(SoundDefinition))]
[CanEditMultipleObjects]
public sealed class SoundDefinitionEditor : Editor
{
    public override VisualElement CreateInspectorGUI()
    {
        VisualElement root = new VisualElement();
        Button openButton = new Button(() => SoundEditorWindow.Open((SoundDefinition)target))
        {
            text = "Open Sound Editor"
        };
        root.Add(openButton);
        root.Add(new HelpBox("음원별 시작·종료와 페이드를 Sound Editor에서 파형과 함께 조절할 수 있습니다. 설정이 없는 음원은 전체 구간으로 재생됩니다.", HelpBoxMessageType.Info));
        InspectorElement.FillDefaultInspector(root, serializedObject, this);
        return root;
    }
}
