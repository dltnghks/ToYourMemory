using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(DialogueEffectBinding))]
public sealed class DialogueEffectBindingEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        DialogueEffectBinding binding = (DialogueEffectBinding)target;
        if (binding.TryGetConfigurationError(out string error))
        {
            EditorGUILayout.HelpBox(error, MessageType.Warning);
        }
        else
        {
            EditorGUILayout.HelpBox("The binding executes when a dialogue line publishes this Event Definition.", MessageType.Info);
        }
    }
}