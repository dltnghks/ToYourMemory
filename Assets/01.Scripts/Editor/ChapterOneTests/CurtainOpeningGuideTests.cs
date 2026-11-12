using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[Category("CH1")]
public sealed class CurtainOpeningGuideTests
{
    private const string CurtainPath = "Assets/04.Prefabs/Chapter01/Gameplay/Puzzles/CH01_Curtain.prefab";
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject curtain;

    [SetUp]
    public void SetUp()
    {
        curtain = PrefabUtility.LoadPrefabContents(CurtainPath);
    }

    [TearDown]
    public void TearDown()
    {
        PrefabUtility.UnloadPrefabContents(curtain);
    }

    [TestCase(PuzzleState.Available, true)]
    [TestCase(PuzzleState.InProgress, true)]
    [TestCase(PuzzleState.Solved, false)]
    [TestCase(PuzzleState.Completed, false)]
    [TestCase(PuzzleState.Rewarded, false)]
    public void RestoredPuzzleState_ChangesTheClothWhileMoonlightRemains(PuzzleState state, bool visible)
    {
        ApplyRestoredState(state);
        Light moonlight = curtain.transform.Find("Visual/Moonlight").GetComponent<Light>();
        Assert.That(moonlight.isActiveAndEnabled, Is.True);
        Assert.That(curtain.transform.Find("Visual/BeforeCompletion").gameObject.activeInHierarchy, Is.EqualTo(visible));
        Assert.That(curtain.transform.Find("Visual/AfterCompletion").gameObject.activeInHierarchy, Is.EqualTo(!visible));
    }

    [Test]
    public void Moonlight_IsBehindTheClothWithCoolColorAndSoftShadows()
    {
        Transform source = curtain.transform.Find("Visual/Moonlight");
        Light moonlight = source.GetComponent<Light>();
        Bounds cloth = curtain.transform.Find("Visual/BeforeCompletion/CH01_PROP_Curtain_01").GetComponent<Renderer>().bounds;
        Assert.That(source.position.x, Is.GreaterThan(cloth.max.x));
        Assert.That(moonlight.shadowNearPlane, Is.LessThan(source.position.x - cloth.max.x));
        Assert.That(moonlight.color.b, Is.GreaterThan(moonlight.color.g));
        Assert.That(moonlight.color.g, Is.GreaterThan(moonlight.color.r));
        Assert.That(moonlight.shadows, Is.EqualTo(LightShadows.Soft));
        Assert.That(curtain.GetComponentsInChildren<Renderer>(true), Has.Length.EqualTo(2));
        Assert.That(curtain.GetComponentsInChildren<Light>(true), Has.Length.EqualTo(1));
        foreach (Renderer renderer in curtain.GetComponentsInChildren<Renderer>(true))
        {
            Assert.That(renderer.shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.TwoSided));
        }
    }

    [Test]
    public void ResetAfterOpening_RestoresTheClothWithoutRestartingMoonlight()
    {
        Light moonlight = curtain.GetComponentInChildren<Light>();
        for (int i = 0; i < 2; i++)
        {
            ApplyRestoredState(PuzzleState.Solved);
            ApplyRestoredState(PuzzleState.Available);
            Assert.That(curtain.GetComponentInChildren<Light>(), Is.SameAs(moonlight));
            Assert.That(curtain.transform.Find("Visual/BeforeCompletion").gameObject.activeInHierarchy, Is.True);
        }
    }

    [Test]
    public void LightGuide_DoesNotInterceptTheCurtainClick()
    {
        Transform source = curtain.transform.Find("Visual/Moonlight");
        Assert.That(source.GetComponentsInChildren<Collider>(true), Is.Empty);
        Collider target = curtain.transform.Find("Interaction/CurtainClick").GetComponent<Collider>();
        Vector3 origin = target.bounds.center + Vector3.left * 1.6f;
        Physics.SyncTransforms();
        Assert.That(curtain.scene.GetPhysicsScene().Raycast(origin, Vector3.right, out RaycastHit hit,
            2f, ~0, QueryTriggerInteraction.Collide), Is.True);
        Assert.That(hit.collider, Is.SameAs(target));
    }

    [Test]
    public void ChapterOneStartingCamera_FramesTheWholeCurtainWithoutTurningThePlayer()
    {
        Scene preview = EditorSceneManager.OpenPreviewScene("Assets/00.Scenes/Chap_01.unity");
        GameObject[] roots = preview.GetRootGameObjects();
        ThirdPersonCameraController controller = roots.SelectMany(root => root.GetComponentsInChildren<ThirdPersonCameraController>()).Single();
        bool initialized = false;
        try
        {
            Transform authoredCurtain = roots.Single(root => root.name == "CH01_Map").transform.Find("Gameplay/Curtain");
            Quaternion facing = controller.transform.rotation;
            typeof(ThirdPersonCameraController).GetMethod("Awake", PrivateInstance).Invoke(controller, null);
            typeof(ThirdPersonCameraController).GetMethod("OnEnable", PrivateInstance).Invoke(controller, null);
            initialized = true;
            object[] pose = { Vector3.zero, Vector3.zero };
            typeof(ThirdPersonCameraController).GetMethod("GetPreferredCameraPose", PrivateInstance).Invoke(controller, pose);
            SerializedObject settings = new SerializedObject(controller);
            Transform target = (Transform)settings.FindProperty("orbitTarget").objectReferenceValue;
            Camera camera = ((Transform)settings.FindProperty("cameraTransform").objectReferenceValue).GetComponent<Camera>();
            camera.transform.SetPositionAndRotation((Vector3)pose[0], target.rotation);
            camera.aspect = 16f / 9f;
            Bounds bounds = authoredCurtain.Find("Visual/BeforeCompletion/CH01_PROP_Curtain_01").GetComponent<Renderer>().bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = bounds.center + Vector3.Scale(bounds.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                Vector3 screen = camera.WorldToViewportPoint(corner);
                Assert.That(screen.z, Is.GreaterThan(0f));
                Assert.That(screen.x, Is.InRange(0.04f, 0.96f));
                Assert.That(screen.y, Is.InRange(0.04f, 0.96f));
            }
            Assert.That(Quaternion.Angle(facing, controller.transform.rotation), Is.LessThan(0.001f));
        }
        finally
        {
            if (initialized)
            {
                typeof(ThirdPersonCameraController).GetMethod("OnDisable", PrivateInstance).Invoke(controller, null);
            }
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    private void ApplyRestoredState(PuzzleState state)
    {
        SerializedObject data = new SerializedObject(curtain.GetComponent<PuzzleController>());
        data.FindProperty("state").enumValueIndex = (int)state;
        data.ApplyModifiedPropertiesWithoutUndo();
        curtain.GetComponent<PuzzleWorldState>().RefreshState();
    }
}
