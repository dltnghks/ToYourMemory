string action = "ACTION";
System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
if (action == "setup")
{
    UnityEngine.SceneManagement.Scene original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
    UnityEngine.SceneManagement.Scene scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Additive);
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
    System.AppDomain.CurrentDomain.SetData("SettingsVisualOriginalScene", original);
    System.AppDomain.CurrentDomain.SetData("SettingsVisualScene", scene);
    System.Type type = System.AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("SettingsAudioPreviewTests")).First(t => t != null);
    object fixture = System.Activator.CreateInstance(type);
    type.GetMethod("SetUp").Invoke(fixture, null);
    System.AppDomain.CurrentDomain.SetData("SettingsVisualFixture", fixture);
    UnityEngine.GameObject canvasObject = new UnityEngine.GameObject("SettingsVisualCanvas", typeof(UnityEngine.RectTransform), typeof(UnityEngine.Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
    UnityEngine.Canvas canvas = canvasObject.GetComponent<UnityEngine.Canvas>();
    UnityEngine.UI.CanvasScaler scaler = canvasObject.GetComponent<UnityEngine.UI.CanvasScaler>();
    scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
    scaler.referenceResolution = new UnityEngine.Vector2(1920f, 1080f);
    UnityEngine.Camera camera = new UnityEngine.GameObject("SettingsVisualCamera").AddComponent<UnityEngine.Camera>();
    camera.enabled = false;
    camera.transform.position = new UnityEngine.Vector3(0f, 0f, -1000f);
    camera.orthographic = true;
    camera.orthographicSize = 540f;
    camera.farClipPlane = 2000f;
    camera.clearFlags = UnityEngine.CameraClearFlags.SolidColor;
    camera.backgroundColor = new UnityEngine.Color(.12f, .1f, .09f);
    camera.cullingMask = 1 << 5;
    camera.targetTexture = new UnityEngine.RenderTexture(1920, 1080, 24);
    canvas.renderMode = UnityEngine.RenderMode.ScreenSpaceCamera;
    canvas.worldCamera = camera;
    canvas.planeDistance = 100f;
    canvas.additionalShaderChannels = UnityEngine.AdditionalCanvasShaderChannels.TexCoord1 | UnityEngine.AdditionalCanvasShaderChannels.Normal | UnityEngine.AdditionalCanvasShaderChannels.Tangent;
    UnityEngine.GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/04.Prefabs/UI/Popup/UISetting/UISetting.prefab");
    UISettingPopup popup = UnityEngine.Object.Instantiate(prefab, canvas.transform).GetComponent<UISettingPopup>();
    popup.name = "SettingsVisualPopup";
    UnityEditor.SerializedObject presentation = new UnityEditor.SerializedObject(popup.GetComponent<UIPresentation>());
    presentation.FindProperty("preset").objectReferenceValue = null;
    presentation.ApplyModifiedPropertiesWithoutUndo();
    typeof(UISettingPopup).GetMethod("Awake", flags).Invoke(popup, null);
    foreach (SettingToggleOption toggle in popup.GetComponentsInChildren<SettingToggleOption>(true))
    {
        typeof(SettingToggleOption).GetMethod("Awake", flags).Invoke(toggle, null);
    }
    foreach (UnityEngine.Transform child in canvas.GetComponentsInChildren<UnityEngine.Transform>(true)) { child.gameObject.layer = 5; }
    popup.Show();
    typeof(UISettingPopup).GetMethod("ShowCategory", flags).Invoke(popup, new object[] { SettingCategory.Game });
    UnityEngine.Canvas.ForceUpdateCanvases();
    return "Ready for rendering next frame";
}
UnityEngine.GameObject root = UnityEngine.Resources.FindObjectsOfTypeAll<UnityEngine.GameObject>().First(g => g.name == "SettingsVisualCanvas");
UnityEngine.Camera cam = UnityEngine.Resources.FindObjectsOfTypeAll<UnityEngine.Camera>().First(c => c.name == "SettingsVisualCamera");
UISettingPopup view = root.GetComponentInChildren<UISettingPopup>(true);
if (action == "cleanup")
{
    typeof(UISettingPopup).GetField("isEditingSettings", flags).SetValue(view, false);
    UnityEngine.Object.DestroyImmediate(root);
    UnityEngine.RenderTexture rt = cam.targetTexture;
    cam.targetTexture = null;
    UnityEngine.Object.DestroyImmediate(cam.gameObject);
    UnityEngine.Object.DestroyImmediate(rt);
    object fixture = System.AppDomain.CurrentDomain.GetData("SettingsVisualFixture");
    fixture.GetType().GetMethod("TearDown").Invoke(fixture, null);
    UnityEngine.SceneManagement.Scene original = (UnityEngine.SceneManagement.Scene)System.AppDomain.CurrentDomain.GetData("SettingsVisualOriginalScene");
    UnityEngine.SceneManagement.Scene scene = (UnityEngine.SceneManagement.Scene)System.AppDomain.CurrentDomain.GetData("SettingsVisualScene");
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
    UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
    System.AppDomain.CurrentDomain.SetData("SettingsVisualFixture", null);
    return new { original.path, original.isDirty };
}
if (action == "audio" || action == "game")
{
    string buttonName = action == "audio" ? "AudioButton" : "GameButton";
    SettingTabButton tab = view.GetComponentsInChildren<SettingTabButton>(true).Single(t => t.name == buttonName);
    tab.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
}
UnityEngine.Canvas.ForceUpdateCanvases();
cam.Render();
UnityEngine.RenderTexture previous = UnityEngine.RenderTexture.active;
UnityEngine.RenderTexture.active = cam.targetTexture;
UnityEngine.Texture2D texture = new UnityEngine.Texture2D(1920, 1080, UnityEngine.TextureFormat.RGB24, false);
texture.ReadPixels(new UnityEngine.Rect(0f, 0f, 1920f, 1080f), 0, 0);
texture.Apply();
System.IO.File.WriteAllBytes("Artifacts/Diagnostics/popup-tab-offset-2026-11-14/" + action + ".png", texture.EncodeToPNG());
UnityEngine.Object.DestroyImmediate(texture);
UnityEngine.RenderTexture.active = previous;
PopupTabLayout tabLayout = view.GetComponentInChildren<PopupTabLayout>(true);
return new { selected = tabLayout.SelectedTab.name, spacing = tabLayout.SlotLayout.spacing, followingOffset = tabLayout.FollowingTabsOffsetY,
    tabs = tabLayout.Tabs.Select(t => new { t.name, selected = t.IsSelected, position = ((UnityEngine.RectTransform)t.transform).anchoredPosition.ToString() }).ToArray() };