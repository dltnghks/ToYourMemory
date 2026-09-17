using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class CH1MapPrefabTests
{
    private const string VisualsPath = "Assets/04.Prefabs/Chapter01/CH1MapVisuals.prefab";
    private const string MapPath = "Assets/04.Prefabs/Chapter01/CH1Map.prefab";
    private const string MirrorPath = "Assets/04.Prefabs/UI/Popup/Puzzle/CH1MirrorEnvironment.prefab";

    [Test]
    public void SharedVisuals_ContainNoGameplayOrPhysics()
    {
        GameObject visuals = LoadPrefab(VisualsPath);

        Assert.IsNotEmpty(visuals.GetComponentsInChildren<Renderer>(true));
        Assert.IsEmpty(visuals.GetComponentsInChildren<MonoBehaviour>(true));
        Assert.IsEmpty(visuals.GetComponentsInChildren<Collider>(true));
        Assert.IsEmpty(visuals.GetComponentsInChildren<Rigidbody>(true));
        Assert.IsEmpty(visuals.GetComponentsInChildren<Camera>(true));
        Assert.IsEmpty(visuals.GetComponentsInChildren<Light>(true));
    }

    [Test]
    public void GameplayMap_InheritsVisualsAndRetainsPuzzleReferences()
    {
        GameObject map = LoadPrefab(MapPath);

        Assert.AreEqual(PrefabAssetType.Variant, PrefabUtility.GetPrefabAssetType(map));
        Assert.AreEqual(LoadPrefab(VisualsPath), PrefabUtility.GetCorrespondingObjectFromSource(map));
        Assert.IsNotEmpty(map.GetComponentsInChildren<Collider>(true));
        Assert.AreEqual(12, map.GetComponentsInChildren<PuzzleController>(true).Length);

        foreach (PuzzleInteractable interactable in map.GetComponentsInChildren<PuzzleInteractable>(true))
        {
            Assert.IsNotNull(interactable.PuzzleController, interactable.name);
            Assert.IsTrue(interactable.PuzzleController.transform.IsChildOf(map.transform), interactable.name);
        }

        foreach (PuzzleController controller in map.GetComponentsInChildren<PuzzleController>(true))
        {
            Assert.IsNotNull(controller.Definition, controller.name);
        }
    }

    [Test]
    public void MirrorEnvironment_ReferencesSharedVisualsWithoutGameplay()
    {
        GameObject mirror = LoadPrefab(MirrorPath);
        Transform visuals = mirror.transform.Find("CH1MapVisuals");

        Assert.IsNotNull(visuals);
        Assert.AreEqual(LoadPrefab(VisualsPath), PrefabUtility.GetCorrespondingObjectFromSource(visuals.gameObject));
        Assert.IsEmpty(mirror.GetComponentsInChildren<PuzzleController>(true));
        Assert.IsEmpty(mirror.GetComponentsInChildren<PuzzleInteractable>(true));
        Assert.IsEmpty(mirror.GetComponentsInChildren<Collider>(true));
        Assert.IsNotNull(mirror.transform.Find("MirrorSurfaceAnchor"));
        Assert.IsNotNull(mirror.transform.Find("RearWallTarget"));
        Assert.IsNotNull(mirror.transform.Find("ReflectionFillLight").GetComponent<Light>());
    }

    [Test]
    public void GameplayMap_VisualBranchesContainNoGameplayComponents()
    {
        GameObject map = LoadPrefab(MapPath);
        foreach (string branchName in new[] { "RoomGeometry", "RearWall", "Props" })
        {
            Transform branch = map.transform.Find(branchName);
            Assert.IsNotNull(branch, branchName);
            Assert.IsEmpty(branch.GetComponentsInChildren<MonoBehaviour>(true), branchName);
            Assert.IsEmpty(branch.GetComponentsInChildren<Collider>(true), branchName);
        }

        Transform gameplay = map.transform.Find("Gameplay");
        Assert.IsNotNull(gameplay);
        Assert.AreEqual(35, gameplay.GetComponentsInChildren<Collider>(true).Length);
        Assert.AreEqual(12, gameplay.GetComponentsInChildren<PuzzleController>(true).Length);
        Assert.IsEmpty(gameplay.GetComponentsInChildren<Renderer>(true));
    }

    [Test]
    public void GameplayMap_InteractionRootsOwnCollidersAndControllerReferences()
    {
        GameObject map = LoadPrefab(MapPath);
        Transform props = map.transform.Find("Gameplay/Props");
        Assert.IsNotNull(props);
        Assert.AreEqual(10, props.childCount);

        foreach (Transform prop in props)
        {
            Assert.Less(Vector3.Distance(Vector3.one, prop.localScale), 0.0001f, prop.name);
            PuzzleInteractable interactable = prop.GetComponent<PuzzleInteractable>();
            Assert.IsNotNull(interactable, prop.name);
            Assert.IsNotNull(interactable.PuzzleController, prop.name);
            Assert.IsTrue(interactable.PuzzleController.transform.IsChildOf(prop), prop.name);
            Collider[] colliders = prop.GetComponentsInChildren<Collider>(true);
            Assert.IsNotEmpty(colliders, prop.name);

            foreach (Collider collider in colliders)
            {
                Assert.AreEqual(interactable, collider.GetComponentInParent<PuzzleInteractable>(true), prop.name);
            }

            PuzzleSequenceController sequence = prop.GetComponent<PuzzleSequenceController>();
            if (sequence == null)
            {
                continue;
            }

            SerializedObject serializedSequence = new SerializedObject(sequence);
            Assert.AreEqual(interactable, serializedSequence.FindProperty("puzzleInteractable").objectReferenceValue);
            SerializedProperty puzzles = serializedSequence.FindProperty("puzzles");
            for (int i = 0; i < puzzles.arraySize; i++)
            {
                PuzzleController controller = puzzles.GetArrayElementAtIndex(i).objectReferenceValue as PuzzleController;
                Assert.IsNotNull(controller, prop.name);
                Assert.IsTrue(controller.transform.IsChildOf(prop), prop.name);
            }
        }
    }

    private static GameObject LoadPrefab(string path)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        Assert.IsNotNull(prefab, path);
        return prefab;
    }
}
