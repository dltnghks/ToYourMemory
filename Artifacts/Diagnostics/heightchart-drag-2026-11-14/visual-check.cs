// Run through Unity eval with ACTION replaced: setup, before, halfway, complete, cleanup.
string action = "ACTION";
System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
if (action == "setup")
{
    System.Type type = System.AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("HeightChartBrushingTests")).First(t => t != null);
    object created = System.Activator.CreateInstance(type);
    type.GetMethod("SetUp").Invoke(created, null);
    System.AppDomain.CurrentDomain.SetData("HeightChartDiagnostic", created);
    HeightChartPuzzlePopup view = (HeightChartPuzzlePopup)type.GetField("popup", flags).GetValue(created);
    UnityEngine.Canvas canvas = view.GetComponentInParent<UnityEngine.Canvas>();
    UnityEngine.Camera camera = new UnityEngine.GameObject("HeightChartDiagnosticCamera").AddComponent<UnityEngine.Camera>();
    camera.enabled = false;
    camera.transform.position = new UnityEngine.Vector3(0f, 0f, -1000f);
    camera.orthographic = true;
    camera.orthographicSize = 540f;
    camera.farClipPlane = 2000f;
    camera.cullingMask = 1 << 5;
    camera.clearFlags = UnityEngine.CameraClearFlags.SolidColor;
    camera.backgroundColor = new UnityEngine.Color(.12f, .1f, .09f);
    camera.targetTexture = new UnityEngine.RenderTexture(1920, 1080, 24);
    canvas.renderMode = UnityEngine.RenderMode.ScreenSpaceCamera;
    canvas.worldCamera = camera;
    canvas.planeDistance = 100f;
    foreach (UnityEngine.Transform child in canvas.GetComponentsInChildren<UnityEngine.Transform>(true)) { child.gameObject.layer = 5; }
    UnityEngine.GameObject audioObject = new UnityEngine.GameObject("HeightChartDiagnosticAudio");
    AudioManager audio = audioObject.AddComponent<AudioManager>();
    typeof(AudioManager).GetMethod("Awake", flags).Invoke(audio, null);
    typeof(GameServices).GetField("audio", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).SetValue(null, audio);
    UnityEngine.Canvas.ForceUpdateCanvases();
    return "Ready for rendering on the next Editor frame";
}
object test = System.AppDomain.CurrentDomain.GetData("HeightChartDiagnostic");
System.Type testType = test.GetType();
UnityEngine.Camera cam = UnityEngine.Resources.FindObjectsOfTypeAll<UnityEngine.Camera>().First(c => c.name == "HeightChartDiagnosticCamera");
if (action == "cleanup")
{
    UnityEngine.GameObject audioObject = UnityEngine.Resources.FindObjectsOfTypeAll<UnityEngine.GameObject>().First(g => g.name == "HeightChartDiagnosticAudio");
    UnityEngine.Object.DestroyImmediate(audioObject);
    UnityEngine.RenderTexture target = cam.targetTexture;
    cam.targetTexture = null;
    UnityEngine.Object.DestroyImmediate(cam.gameObject);
    UnityEngine.Object.DestroyImmediate(target);
    testType.GetMethod("TearDown").Invoke(test, null);
    System.AppDomain.CurrentDomain.SetData("HeightChartDiagnostic", null);
    return new { scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path, dirty = UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty };
}
HeightChartPuzzlePopup popup = (HeightChartPuzzlePopup)testType.GetField("popup", flags).GetValue(test);
HeightChartDustTarget[] dust = (HeightChartDustTarget[])testType.GetField("dust", flags).GetValue(test);
UnityEngine.UI.GraphicRaycaster raycaster = (UnityEngine.UI.GraphicRaycaster)testType.GetField("raycaster", flags).GetValue(test);
UnityEngine.Canvas.ForceUpdateCanvases();
cam.Render();
bool soundDuringStroke = false;
if (action == "halfway" || action == "complete")
{
    int steps = action == "halfway" ? 2 : 4;
    for (int i = 0; i < steps && dust[0].gameObject.activeSelf; i++)
    {
        float x = i % 2 == 0 ? .15f : .85f;
        UnityEngine.RectTransform rect = (UnityEngine.RectTransform)dust[0].transform;
        UnityEngine.Vector2 local = new UnityEngine.Vector2(UnityEngine.Mathf.Lerp(rect.rect.xMin, rect.rect.xMax, x), rect.rect.center.y);
        UnityEngine.EventSystems.PointerEventData pointer = new UnityEngine.EventSystems.PointerEventData(null)
        {
            position = UnityEngine.RectTransformUtility.WorldToScreenPoint(cam, rect.TransformPoint(local)),
            pointerId = -1,
            button = UnityEngine.EventSystems.PointerEventData.InputButton.Left
        };
        System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult> hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
        raycaster.Raycast(pointer, hits);
        pointer.pointerCurrentRaycast = hits[0];
        pointer.pointerPressRaycast = hits[0];
        if (action == "halfway" && i == 0)
        {
            UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);
        }
        else
        {
            UnityEngine.EventSystems.ExecuteEvents.Execute(popup.gameObject, pointer, UnityEngine.EventSystems.ExecuteEvents.dragHandler);
        }
        soundDuringStroke |= typeof(HeightChartPuzzlePopup).GetField("cleaningSound", flags).GetValue(popup) != null;
    }
}
UnityEngine.Canvas.ForceUpdateCanvases();
cam.Render();
UnityEngine.RenderTexture old = UnityEngine.RenderTexture.active;
UnityEngine.RenderTexture.active = cam.targetTexture;
UnityEngine.Texture2D texture = new UnityEngine.Texture2D(1920, 1080, UnityEngine.TextureFormat.RGB24, false);
texture.ReadPixels(new UnityEngine.Rect(0f, 0f, 1920f, 1080f), 0, 0);
texture.Apply();
System.IO.File.WriteAllBytes("Artifacts/Diagnostics/heightchart-drag-2026-11-14/" + action + ".png", texture.EncodeToPNG());
UnityEngine.Object.DestroyImmediate(texture);
UnityEngine.RenderTexture.active = old;
return new { dust = dust[0].name, fraction = dust[0].CleanedFraction, alpha = dust[0].GetComponent<UnityEngine.UI.Image>().color.a, active = dust[0].gameObject.activeSelf, soundDuringStroke, soundAtEnd = typeof(HeightChartPuzzlePopup).GetField("cleaningSound", flags).GetValue(popup) != null };
