using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[Category("CH1")]
public sealed class ChapterOneGameplayPrefabTests
{
    private const string MapPath = "Assets/04.Prefabs/Chapter01/CH01_Map.prefab";
    private const string GameplayPath = "Assets/04.Prefabs/Chapter01/Gameplay";
    private const string BoxBasePath = GameplayPath + "/Movable/CH01_MovableBox.prefab";

    [TestCase("Polaroid", "CH01_Polaroid")]
    [TestCase("Door", "CH01_Door")]
    [TestCase("Ladder", "CH01_Ladder")]
    [TestCase("TreasureChest", "CH01_TreasureChest")]
    [TestCase("Curtain", "CH01_Curtain")]
    [TestCase("MusicBox", "CH01_MusicBox")]
    [TestCase("Mirror", "CH01_Mirror")]
    [TestCase("HeightChart", "CH01_HeightChart")]
    [TestCase("MovingDrawer", "CH01_MovingDrawer")]
    [TestCase("CH01_PUZZLE_PROP_towel", "CH01_RepairTowel")]
    public void Map_PuzzleUsesItsOwnPrefabAndKeepsInternalWiring(string objectName, string assetName)
    {
        GameObject map = LoadMap();
        Transform puzzle = map.transform.Find("Gameplay/" + objectName);
        string expectedPath = GameplayPath + "/Puzzles/" + assetName + ".prefab";

        Assert.That(PrefabUtility.IsAnyPrefabInstanceRoot(puzzle.gameObject), Is.True, objectName);
        Assert.That(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(puzzle.gameObject), Is.EqualTo(expectedPath));

        PuzzleInteractable interactable = puzzle.GetComponent<PuzzleInteractable>();
        Assert.That(interactable.PuzzleController, Is.Not.Null, objectName);
        Assert.That(interactable.PuzzleController.transform.IsChildOf(puzzle), Is.True, objectName);
        foreach (PuzzleController controller in puzzle.GetComponentsInChildren<PuzzleController>(true))
        {
            Assert.That(controller.Definition, Is.Not.Null, controller.name);
        }

        PuzzleCameraPresentation presentation = puzzle.GetComponent<PuzzleCameraPresentation>();
        Assert.That(presentation, Is.Not.Null, objectName);
        foreach (string property in new[] { "cameraPose", "focusTarget" })
        {
            Transform target = ReadReference(presentation, property) as Transform;
            Assert.That(target, Is.Not.Null, objectName + "/" + property);
            Assert.That(target.IsChildOf(puzzle), Is.True, objectName + "/" + property);
        }

        PuzzleSequenceController sequence = puzzle.GetComponent<PuzzleSequenceController>();
        if (sequence != null)
        {
            SerializedObject data = new SerializedObject(sequence);
            Assert.That(data.FindProperty("puzzleInteractable").objectReferenceValue, Is.SameAs(interactable));
            SerializedProperty controllers = data.FindProperty("puzzles");
            for (int i = 0; i < controllers.arraySize; i++)
            {
                PuzzleController controller = controllers.GetArrayElementAtIndex(i).objectReferenceValue as PuzzleController;
                Assert.That(controller, Is.Not.Null, objectName);
                Assert.That(controller.transform.IsChildOf(puzzle), Is.True, objectName);
            }
        }
    }

    [TestCase("Gameplay/Box01", "CH01_Box01", "15eeb2e264d144c99cd9a86d816f8b70", true)]
    [TestCase("Gameplay/BoxStack/Box02", "CH01_Box02", "2966499ef37f4910854ccf647272b31b", true)]
    [TestCase("Gameplay/BoxStack/Box03", "CH01_Box03", "e5f070c49837447d82166fd794825f2c", false)]
    public void Map_BoxUsesSharedBaseAndRetainsItsSaveIdentity(string objectPath, string assetName, string objectId, bool movable)
    {
        GameObject map = LoadMap();
        Transform box = map.transform.Find(objectPath);
        string assetPath = GameplayPath + "/Movable/" + assetName + ".prefab";
        GameObject variant = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);

        Assert.That(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(box.gameObject), Is.EqualTo(assetPath));
        Assert.That(PrefabUtility.GetPrefabAssetType(variant), Is.EqualTo(PrefabAssetType.Variant));
        Assert.That(AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(variant)), Is.EqualTo(BoxBasePath));
        Assert.That(box.GetComponent<MovableObject>().enabled, Is.EqualTo(movable));

        SaveableWorldTransform saveable = box.GetComponent<SaveableWorldTransform>();
        Assert.That(saveable.ObjectId, Is.EqualTo(objectId));
        Assert.That(ReadReference(saveable, "reference"), Is.SameAs(map.transform));
    }

    [Test]
    public void ChapterScene_CurtainCompletionInvokesScenePuzzleUnlock()
    {
        Scene preview = EditorSceneManager.OpenPreviewScene("Assets/00.Scenes/Chap_01.unity");
        try
        {
            GameObject[] roots = preview.GetRootGameObjects();
            PuzzleController curtain = roots.Single(root => root.name == "CH01_Map").transform
                .Find("Gameplay/Curtain").GetComponent<PuzzleController>();
            ChapterOneDialogueFlow chapterFlow = roots
                .SelectMany(root => root.GetComponentsInChildren<ChapterOneDialogueFlow>(true)).Single();
            FlowActionKey unlock = ReadReference(chapterFlow, "unlockPuzzlesAction") as FlowActionKey;
            FlowDefinition flow = AssetDatabase.LoadAssetAtPath<FlowDefinition>(
                "Assets/08.ScriptableObjects/Core/Flow/Chapter1FlowDefinition.asset");
            FlowRule completion = flow.Rules.Single(rule => rule.RuleId == "ch01.curtain.show_sebastian");

            Assert.That(unlock, Is.Not.Null);
            Assert.That(ReadReference(chapterFlow, "curtainPuzzleDefinition"), Is.SameAs(curtain.Definition));
            Assert.That(completion.Trigger.Type, Is.EqualTo(FlowTriggerType.PuzzleCompleted));
            Assert.That(completion.Trigger.PuzzleDefinition, Is.SameAs(curtain.Definition));
            Assert.That(completion.SuccessActions.Any(action => action.Type == FlowActionType.Invoke && action.ActionKey == unlock), Is.True);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    [Test]
    public void Map_LadderKeepsItsDoorAnchorAndWorldSaveBinding()
    {
        GameObject map = LoadMap();
        ChapterOneLadderPlacement placement = map.transform.Find("Gameplay/Ladder").GetComponent<ChapterOneLadderPlacement>();
        Assert.That(ReadReference(placement, "placementAnchor"), Is.SameAs(map.transform.Find("Gameplay/Door")));

        SaveableWorldTransform ladder = map.transform.Find("Gameplay/Ladder").GetComponentInChildren<SaveableWorldTransform>(true);
        Assert.That(ladder.ObjectId, Is.EqualTo("23ab134e1cc044e4ac4d24328a028c65"));
        Assert.That(ReadReference(ladder, "reference"), Is.SameAs(map.transform));
    }

    [Test]
    public void StandalonePrefabs_DoNotOwnMapReferencesOrPlacementIds()
    {
        string[] paths = AssetDatabase.FindAssets("t:Prefab", new[] { GameplayPath }).Select(AssetDatabase.GUIDToAssetPath).ToArray();
        Assert.That(paths, Has.Length.EqualTo(14));
        foreach (string path in paths)
        {
            Assert.That(AssetDatabase.GetDependencies(path, false), Does.Not.Contain(MapPath), path);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            foreach (SaveableWorldTransform saveable in prefab.GetComponentsInChildren<SaveableWorldTransform>(true))
            {
                Assert.That(saveable.ObjectId, Is.Null.Or.Empty, path);
                Assert.That(ReadReference(saveable, "reference"), Is.Null, path);
            }
            Assert.That(prefab.GetComponentsInChildren<Transform>(true)
                .Sum(transform => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject)), Is.Zero, path);
        }
    }

    [Test]
    public void ChapterScene_GatesAndSaveBindingsReferenceItsMapInstance()
    {
        Scene preview = EditorSceneManager.OpenPreviewScene("Assets/00.Scenes/Chap_01.unity");
        try
        {
            GameObject[] roots = preview.GetRootGameObjects();
            Transform map = roots.Single(root => root.name == "CH01_Map").transform;
            PuzzleController curtain = map.Find("Gameplay/Curtain").GetComponent<PuzzleController>();
            PuzzlePresentationGate gate = roots.SelectMany(root => root.GetComponentsInChildren<PuzzlePresentationGate>(true)).Single();
            PuzzleVignetteState vignette = roots.SelectMany(root => root.GetComponentsInChildren<PuzzleVignetteState>(true)).Single();
            Assert.That(ReadReference(gate, "unlockPuzzle"), Is.SameAs(curtain));
            Assert.That(ReadReference(vignette, "puzzleController"), Is.SameAs(curtain));

            ChapterSceneBindings bindings = roots.SelectMany(root => root.GetComponentsInChildren<ChapterSceneBindings>(true)).Single();
            SerializedProperty objects = new SerializedObject(bindings).FindProperty("movableObjects");
            Object[] savedObjects = Enumerable.Range(0, objects.arraySize)
                .Select(index => objects.GetArrayElementAtIndex(index).objectReferenceValue).ToArray();
            SaveableWorldTransform[] expected = map.GetComponentsInChildren<SaveableWorldTransform>(true);
            CollectionAssert.AreEquivalent(expected, savedObjects);
            Assert.That(expected.Select(saveable => saveable.ObjectId).Distinct().Count(), Is.EqualTo(expected.Length));
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    [Test]
    public void Map_DeskOcclusionStillReferencesTheDrawerRenderers()
    {
        GameObject map = LoadMap();
        CameraOccluder desk = map.transform.Find("Props/Room_01_0528/Desk/Collision").GetComponent<CameraOccluder>();
        SerializedProperty renderers = new SerializedObject(desk).FindProperty("renderers");
        Object[] assigned = Enumerable.Range(0, renderers.arraySize)
            .Select(index => renderers.GetArrayElementAtIndex(index).objectReferenceValue).ToArray();
        Transform drawer = map.transform.Find("Gameplay/MovingDrawer/Visual/Drawer_01");
        foreach (string name in new[] { "CH01_PROP_Desk_Opne.001", "CH01_PROP_Desk_Opne.002", "CH01_PROP_Desk_Opne" })
        {
            Renderer renderer = drawer.Find(name).GetComponent<Renderer>();
            CollectionAssert.Contains(assigned, renderer, name);
        }
    }

    private static GameObject LoadMap()
    {
        return AssetDatabase.LoadAssetAtPath<GameObject>(MapPath);
    }

    private static Object ReadReference(Object target, string property)
    {
        return new SerializedObject(target).FindProperty(property).objectReferenceValue;
    }
}
