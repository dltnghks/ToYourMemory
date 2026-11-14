System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
CursorManager previousCursor = typeof(GameServices).GetField("cursor", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null) as CursorManager;
bool previousVisible = UnityEngine.Cursor.visible;
UnityEngine.CursorLockMode previousLock = UnityEngine.Cursor.lockState;
UnityEngine.SceneManagement.Scene original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
UnityEngine.SceneManagement.Scene temporary = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Additive);
UnityEngine.SceneManagement.SceneManager.SetActiveScene(temporary);
UnityEngine.GameObject clone = null;
object result = null;
int copiesBefore = UnityEngine.Resources.FindObjectsOfTypeAll<UnityEngine.Texture2D>().Count(t => t.name.EndsWith(" (Runtime Cursor)"));
try
{
    UnityEngine.GameObject core = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/04.Prefabs/Core.prefab");
    CursorManager authored = core.GetComponentInChildren<CursorManager>(true);
    clone = UnityEngine.Object.Instantiate(authored.gameObject);
    CursorManager cursor = clone.GetComponent<CursorManager>();
    typeof(CursorManager).GetMethod("Awake", flags).Invoke(cursor, null);
    typeof(CursorManager).GetMethod("OnEnable", flags).Invoke(cursor, null);
    UnityEngine.Texture2D normal = (UnityEngine.Texture2D)typeof(CursorManager).GetField("resizedDefaultCursor", flags).GetValue(cursor);
    UnityEngine.Texture2D pressed = (UnityEngine.Texture2D)typeof(CursorManager).GetField("resizedPressedCursor", flags).GetValue(cursor);
    UnityEngine.Texture2D source = (UnityEngine.Texture2D)typeof(CursorManager).GetField("defaultCursor", flags).GetValue(cursor);
    UnityEngine.Texture2D pressedSource = (UnityEngine.Texture2D)typeof(CursorManager).GetField("pressedCursor", flags).GetValue(cursor);
    System.IO.File.WriteAllBytes("Artifacts/Diagnostics/cursor-aliasing-2026-11-14/default-after.png", normal.EncodeToPNG());
    System.IO.File.WriteAllBytes("Artifacts/Diagnostics/cursor-aliasing-2026-11-14/interaction-after.png", pressed.EncodeToPNG());
    cursor.SetInteractionAvailable(true);
    bool interactionUsesCache = (UnityEngine.Texture2D)typeof(CursorManager).GetField("appliedCursor", flags).GetValue(cursor) == pressed;
    cursor.SetInteractionAvailable(false);
    bool normalUsesCache = (UnityEngine.Texture2D)typeof(CursorManager).GetField("appliedCursor", flags).GetValue(cursor) == normal;
    result = new
    {
        output = new[] { normal.width, normal.height },
        interactionOutput = new[] { pressed.width, pressed.height },
        source = new[] { source.width, source.height },
        interactionSource = new[] { pressedSource.width, pressedSource.height },
        format = normal.format.ToString(), normal.isReadable, normal.mipmapCount,
        interactionUsesCache, normalUsesCache,
        hotspot = ((UnityEngine.Vector2)typeof(CursorManager).GetField("appliedHotspot", flags).GetValue(cursor)).ToString(),
        cursorMode = new UnityEditor.SerializedObject(cursor).FindProperty("cursorMode").intValue
    };
}
finally
{
    if (clone != null)
    {
        typeof(CursorManager).GetMethod("OnDisable", flags).Invoke(clone.GetComponent<CursorManager>(), null);
        UnityEngine.Object.DestroyImmediate(clone);
    }
    if (previousCursor != null && previousCursor.isActiveAndEnabled)
    {
        bool wasPressed = (bool)typeof(CursorManager).GetField("isPressed", flags).GetValue(previousCursor);
        typeof(CursorManager).GetMethod("ApplyCursor", flags).Invoke(previousCursor, new object[] { wasPressed, true });
    }
    UnityEngine.Cursor.lockState = previousLock;
    UnityEngine.Cursor.visible = previousVisible;
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
    UnityEditor.SceneManagement.EditorSceneManager.CloseScene(temporary, true);
}
return new
{
    result,
    copiesBefore,
    copiesAfter = UnityEngine.Resources.FindObjectsOfTypeAll<UnityEngine.Texture2D>().Count(t => t.name.EndsWith(" (Runtime Cursor)")),
    scene = original.path,
    dirty = original.isDirty
};
