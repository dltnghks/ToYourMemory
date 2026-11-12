using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

[Category("CH1")]
public sealed class ChapterOneDeskCollisionTests
{
    private const string MapPath = "Assets/04.Prefabs/Chapter01/CH01_Map.prefab";
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private readonly Vector3 offset = new Vector3(200f, 200f, 200f);
    private Scene preview;
    private GameObject prop;
    private GameObject player;
    private GameObject pointerObject;

    [SetUp]
    public void SetUp()
    {
        preview = EditorSceneManager.NewPreviewScene();
    }

    [TearDown]
    public void TearDown()
    {
        if (player != null)
        {
            Object.DestroyImmediate(player);
        }
        if (pointerObject != null)
        {
            Object.DestroyImmediate(pointerObject);
        }
        if (prop != null)
        {
            Object.DestroyImmediate(prop);
        }
        EditorSceneManager.ClosePreviewScene(preview);
    }

    [TestCase("Gameplay/Mirror")]
    [TestCase("Gameplay/MusicBox")]
    [TestCase("Props/CH01_PROP_poted_plant_small_01")]
    [TestCase("Props/Room_01_0528/CH01_PROP__globe")]
    [TestCase("Props/Room_01_0528/CH01_PROP_pencil_cup")]
    [TestCase("Props/CH01_PROP_candy")]
    [TestCase("Gameplay/CH01_PUZZLE_PROP_towel")]
    [TestCase("Props/Room_01_0528/CH01_PROP_Cloth_01_v01")]
    [TestCase("Props/Room_01_0528/CH01_PROP_Midel_Shelf")]
    [TestCase("Gameplay/Polaroid")]
    [TestCase("Props/Room_01_0528/CH01_PROP_frame_02")]
    [TestCase("Props/CH01_PROP_Puzzle")]
    public void AuthoredProps_BlockTheLoloCapsule(string path)
    {
        Clone(path);
        Collider[] solids = ActiveSolids(prop);
        Assert.That(solids, Is.Not.Empty, "Click triggers alone do not block the player.");
        Collider surface = solids.OrderByDescending(c => c.bounds.size.sqrMagnitude).First();
        Bounds bounds = surface.bounds;
        CharacterController controller = CreatePlayer();
        controller.stepOffset = 0f;
        float radius = controller.radius * player.transform.lossyScale.x;
        Vector3 center = Vector3.Scale(controller.center, player.transform.lossyScale);
        player.transform.position = new Vector3(bounds.center.x, bounds.center.y, bounds.min.z - radius - 0.1f) - center;
        Physics.SyncTransforms();

        CollisionFlags hit = controller.Move(Vector3.forward * (bounds.size.z + 2f * (radius + 0.1f)));

        Assert.That((hit & CollisionFlags.Sides) != 0, Is.True, "The physical surface must block a horizontal capsule sweep.");
        Assert.That(controller.bounds.center.z, Is.LessThan(bounds.max.z + radius), "The capsule must not pass through the prop.");
    }

    [TestCase("Gameplay/Mirror")]
    [TestCase("Gameplay/MusicBox")]
    [TestCase("Props/CH01_PROP_poted_plant_small_01")]
    [TestCase("Props/Room_01_0528/CH01_PROP__globe")]
    [TestCase("Props/Room_01_0528/CH01_PROP_Midel_Shelf")]
    public void AuthoredProps_SupportTheLoloCapsuleFromAbove(string path)
    {
        Clone(path);
        Bounds bounds = ActiveSolids(prop).OrderByDescending(c => c.bounds.size.sqrMagnitude).First().bounds;
        CharacterController controller = CreatePlayer();
        controller.stepOffset = 0f;
        Vector3 center = Vector3.Scale(controller.center, player.transform.lossyScale);
        float halfHeight = controller.height * player.transform.lossyScale.y * 0.5f;
        player.transform.position = new Vector3(bounds.center.x, bounds.max.y + halfHeight + 0.1f, bounds.center.z) - center;
        Physics.SyncTransforms();

        CollisionFlags hit = controller.Move(Vector3.down * (bounds.size.y + 0.2f));

        Assert.That((hit & CollisionFlags.Below) != 0, Is.True, "The player must land on the prop rather than fall through it.");
        Assert.That(controller.bounds.min.y, Is.GreaterThan(bounds.min.y));
    }

    [Test]
    public void EveryDeskVisual_IncludingHiddenCompletionModels_HasSolidCoverage()
    {
        GameObject map = AssetDatabase.LoadAssetAtPath<GameObject>(MapPath);
        string[] paths =
        {
            "Gameplay/Mirror", "Gameplay/MusicBox", "Props/CH01_PROP_poted_plant_small_01",
            "Props/Room_01_0528/CH01_PROP__globe", "Props/Room_01_0528/CH01_PROP_pencil_cup",
            "Props/CH01_PROP_candy", "Gameplay/CH01_PUZZLE_PROP_towel",
            "Props/Room_01_0528/CH01_PROP_Cloth_01_v01", "Props/Room_01_0528/CH01_PROP_Midel_Shelf",
            "Gameplay/Polaroid", "Props/Room_01_0528/CH01_PROP_frame_02", "Props/CH01_PROP_Puzzle"
        };
        foreach (string path in paths)
        {
            Transform owner = map.transform.Find(path);
            Assert.That(owner, Is.Not.Null, path);
            foreach (MeshFilter visual in owner.GetComponentsInChildren<MeshFilter>(true))
            {
                Assert.That(visual.GetComponentsInChildren<Collider>(true).Any(c => c.enabled && !c.isTrigger), Is.True,
                    path + "/" + visual.name + " needs a physical surface that follows the visual's activation.");
            }
        }
    }

    [TestCase("Gameplay/Mirror")]
    [TestCase("Gameplay/MusicBox")]
    [TestCase("Gameplay/CH01_PUZZLE_PROP_towel")]
    [TestCase("Gameplay/Polaroid")]
    public void NewSolidHits_ResolveTheExistingPuzzleInteraction(string path)
    {
        Clone(path);
        pointerObject = new GameObject("DeskCollisionPointerTest");
        SceneManager.MoveGameObjectToScene(pointerObject, preview);
        PointerInteractionController pointer = pointerObject.AddComponent<PointerInteractionController>();
        PuzzleInteractable expected = prop.GetComponent<PuzzleInteractable>();
        Assert.That(expected, Is.Not.Null);
        MethodInfo resolve = typeof(PointerInteractionController).GetMethod("TryGetPointerInteractable", PrivateInstance);
        foreach (Collider solid in ActiveSolids(prop))
        {
            object[] arguments = { solid, null };
            Assert.That((bool)resolve.Invoke(pointer, arguments), Is.True);
            Assert.That(arguments[1], Is.SameAs(expected), "A physical hit must retain the same puzzle target as its click trigger.");
        }
        Assert.That(prop.GetComponentsInChildren<Collider>(true).Any(c => c.isTrigger && c.enabled), Is.True,
            "Existing generous click triggers must remain enabled.");
    }

    [Test]
    public void MusicBoxCompletionAndReset_SwitchPhysicalSurfacesWithTheModels()
    {
        Clone("Gameplay/MusicBox");
        PuzzleWorldState state = prop.GetComponent<PuzzleWorldState>();
        GameObject before = prop.transform.Find("Visual/BeforeCompletion").gameObject;
        GameObject after = prop.transform.Find("Visual/AfterCompletion").gameObject;
        SetPuzzleState(state, PuzzleState.Available);
        Assert.That(ActiveSolids(before), Is.Not.Empty);
        Assert.That(ActiveSolids(after), Is.Empty);

        SetPuzzleState(state, PuzzleState.Solved);
        Assert.That(ActiveSolids(before), Is.Empty);
        Assert.That(ActiveSolids(after), Is.Not.Empty);
        AssertSolidRayHit(after);

        SetPuzzleState(state, PuzzleState.Rewarded);
        Assert.That(ActiveSolids(after), Is.Not.Empty, "The opened music box remains physical after its reward is collected.");
        SetPuzzleState(state, PuzzleState.Available);
        Assert.That(ActiveSolids(before), Is.Not.Empty);
        Assert.That(ActiveSolids(after), Is.Empty);
        AssertSolidRayHit(before);
    }

    [Test]
    public void RewardedSewing_KeepsVisibleClothSolidButDisablesItsInteraction()
    {
        Clone("Gameplay/CH01_PUZZLE_PROP_towel");
        PuzzleWorldState state = prop.GetComponent<PuzzleWorldState>();
        PuzzleInteractable interaction = prop.GetComponent<PuzzleInteractable>();
        GameObject clickTarget = prop.transform.Find("Interaction").gameObject;
        SetPuzzleState(state, PuzzleState.Available);
        Assert.That(ActiveSolids(prop), Is.Not.Empty);
        Assert.That(interaction.enabled, Is.True);

        SetPuzzleState(state, PuzzleState.Rewarded);

        Assert.That(prop.GetComponentsInChildren<MeshRenderer>().Any(renderer => renderer.enabled), Is.True,
            "The authored cloth remains on the desk after sewing; only its interaction is removed.");
        Assert.That(ActiveSolids(prop), Is.Not.Empty, "The visible cloth must remain physical after sewing.");
        Assert.That(interaction.enabled, Is.False);
        Assert.That(clickTarget.activeSelf, Is.False);
        SetPuzzleState(state, PuzzleState.Available);
        Assert.That(ActiveSolids(prop), Is.Not.Empty);
        Assert.That(interaction.enabled, Is.True);
        Assert.That(clickTarget.activeSelf, Is.True);
    }

    [Test]
    public void Shelf_SupportsItsTopWithoutFillingTheGapBetweenBrackets()
    {
        Clone("Props/Room_01_0528/CH01_PROP_Midel_Shelf");
        Bounds bounds = prop.GetComponent<Renderer>().bounds;
        Collider[] solids = ActiveSolids(prop);
        Vector3 topOrigin = new Vector3(bounds.center.x, bounds.max.y + 0.2f, bounds.center.z);
        Assert.That(solids.Any(c => c.Raycast(new Ray(topOrigin, Vector3.down), out _, 0.3f)), Is.True);
        Vector3 gapOrigin = new Vector3(bounds.center.x, bounds.min.y + 0.1f, bounds.min.z - 0.2f);
        Assert.That(solids.Any(c => c.Raycast(new Ray(gapOrigin, Vector3.forward), out _, bounds.size.z + 0.4f)), Is.False,
            "A whole-shelf bounding box would create an invisible wall under the board.");
    }

    [Test]
    public void GlobeSupport_UsesABoundedDedicatedCollisionMesh()
    {
        Clone("Props/Room_01_0528/CH01_PROP__globe");
        MeshCollider[] meshes = prop.GetComponentsInChildren<MeshCollider>(true);
        Assert.That(meshes.Length, Is.EqualTo(1));
        Assert.That(meshes[0].sharedMesh.triangles.Length / 3, Is.LessThanOrEqualTo(4000));
        Assert.That(meshes[0].sharedMesh,
            Is.Not.SameAs(meshes[0].GetComponentInParent<MeshFilter>().sharedMesh));
        Assert.That(meshes[0].attachedRigidbody, Is.Null);
    }

    private void Clone(string path)
    {
        GameObject map = AssetDatabase.LoadAssetAtPath<GameObject>(MapPath);
        Transform source = map.transform.Find(path);
        Assert.That(source, Is.Not.Null, path);
        prop = Object.Instantiate(source.gameObject);
        SceneManager.MoveGameObjectToScene(prop, preview);
        prop.transform.SetPositionAndRotation(source.position + offset, source.rotation);
        prop.transform.localScale = source.lossyScale;
        prop.SetActive(true);
        Physics.SyncTransforms();
    }

    private CharacterController CreatePlayer()
    {
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/Chapter01/CH01_Player.prefab");
        CharacterController original = source.GetComponentInChildren<CharacterController>(true);
        player = new GameObject("DeskCollisionLolo");
        SceneManager.MoveGameObjectToScene(player, preview);
        player.layer = original.gameObject.layer;
        player.transform.localScale = original.transform.lossyScale;
        CharacterController controller = player.AddComponent<CharacterController>();
        EditorUtility.CopySerialized(original, controller);
        return controller;
    }

    private static Collider[] ActiveSolids(GameObject owner)
    {
        return owner.GetComponentsInChildren<Collider>(true).Where(c => c.enabled && !c.isTrigger && c.gameObject.activeInHierarchy).ToArray();
    }

    private static void SetPuzzleState(PuzzleWorldState state, PuzzleState value)
    {
        PuzzleController controller = new SerializedObject(state).FindProperty("puzzleController").objectReferenceValue as PuzzleController;
        Assert.That(controller, Is.Not.Null);
        SerializedObject serialized = new SerializedObject(controller);
        serialized.FindProperty("state").enumValueIndex = (int)value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        state.RefreshState();
        Physics.SyncTransforms();
    }

    private void AssertSolidRayHit(GameObject owner)
    {
        Collider solid = ActiveSolids(owner).OrderByDescending(c => c.bounds.size.sqrMagnitude).First();
        Bounds bounds = solid.bounds;
        Vector3 origin = bounds.center + Vector3.back * (bounds.extents.z + 0.1f);
        Assert.That(preview.GetPhysicsScene().Raycast(origin, Vector3.forward, out RaycastHit hit, bounds.size.z + 0.2f,
            1, QueryTriggerInteraction.Ignore), Is.True);
        Assert.That(hit.collider.transform.IsChildOf(owner.transform), Is.True);
    }
}
