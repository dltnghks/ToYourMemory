using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class WorldObjectActivationGuardPlaybackTests
{
    private Scene scene;
    private GameObject root;
    private float previousTimeScale;
    private bool previousRunInBackground;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        if (!Application.isPlaying)
        {
            yield return new EnterPlayMode();
        }

        previousTimeScale = Time.timeScale;
        previousRunInBackground = Application.runInBackground;
        Application.runInBackground = true;
        CoreBootstrapper.EnsureInitialized();
        yield return null;
        double deadline = Time.realtimeSinceStartupAsDouble + 15d;
        while (GameServices.SceneFlow.IsTransitioning && Time.realtimeSinceStartupAsDouble < deadline)
        {
            yield return null;
        }

        Assert.That(GameServices.SceneFlow.IsTransitioning, Is.False);
        scene = SceneManager.CreateScene("ActivationGuardPlaybackTests", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
        root = new GameObject("ActivationGuardPlaybackTests");
        SceneManager.MoveGameObjectToScene(root, scene);
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (root != null)
        {
            Object.DestroyImmediate(root);
        }

        if (scene.IsValid() && scene.isLoaded)
        {
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        Time.timeScale = previousTimeScale;
        Application.runInBackground = previousRunInBackground;
        if (Application.isPlaying)
        {
            yield return new ExitPlayMode();
        }
    }

    [UnityTest]
    public IEnumerator DeferredDrawer_RetriesWhilePausedAndMovesThePlayerOnlyOnce()
    {
        GameObject appearance = Child("OpenedDrawer", Vector3.up * 0.5f);
        appearance.AddComponent<BoxCollider>();
        appearance.SetActive(false);
        GameObject before = Child("ClosedDrawer", Vector3.right * 4f);
        GameObject floor = Child("Floor", Vector3.down * 0.1f);
        floor.AddComponent<BoxCollider>().size = new Vector3(10f, 0.2f, 10f);
        floor.SetActive(false);
        GameObject actor = Child("Player", Vector3.zero);
        actor.tag = "Player";
        CharacterController player = actor.AddComponent<CharacterController>();
        player.radius = 0.13f;
        player.height = 0.3f;
        player.center = Vector3.up * 0.15f;
        WorldObjectActivationGuard guard = Child("ActivationSafety", Vector3.up * 0.5f).AddComponent<WorldObjectActivationGuard>();
        Transform point = Child("SafePoint", Vector3.right * 0.9f).transform;
        SerializedObject safety = new SerializedObject(guard);
        safety.FindProperty("activationTarget").objectReferenceValue = appearance;
        safety.FindProperty("safePoints").arraySize = 1;
        safety.FindProperty("safePoints").GetArrayElementAtIndex(0).objectReferenceValue = point;
        safety.ApplyModifiedPropertiesWithoutUndo();
        PuzzleController controller = root.AddComponent<PuzzleController>();
        SerializedObject puzzle = new SerializedObject(controller);
        puzzle.FindProperty("state").enumValueIndex = (int)PuzzleState.Completed;
        puzzle.ApplyModifiedPropertiesWithoutUndo();
        PuzzleWorldState world = root.AddComponent<PuzzleWorldState>();
        SerializedObject settings = new SerializedObject(world);
        settings.FindProperty("puzzleController").objectReferenceValue = controller;
        settings.FindProperty("completionGuard").objectReferenceValue = guard;
        settings.FindProperty("beforeCompletionObjects").arraySize = 1;
        settings.FindProperty("beforeCompletionObjects").GetArrayElementAtIndex(0).objectReferenceValue = before;
        settings.FindProperty("afterCompletionObjects").arraySize = 1;
        settings.FindProperty("afterCompletionObjects").GetArrayElementAtIndex(0).objectReferenceValue = appearance;
        settings.ApplyModifiedPropertiesWithoutUndo();
        yield return null;
        Assert.That(appearance.activeSelf, Is.False);
        Assert.That(before.activeSelf, Is.True);
        Time.timeScale = 0f;
        floor.SetActive(true);
        double deadline = Time.realtimeSinceStartupAsDouble + 2d;
        while (!appearance.activeSelf && Time.realtimeSinceStartupAsDouble < deadline)
        {
            yield return null;
        }

        Assert.That(appearance.activeSelf, Is.True, "Deferred activation must resume automatically without another puzzle event.");
        Assert.That(before.activeSelf, Is.False);
        Assert.That(controller.State, Is.EqualTo(PuzzleState.Completed));
        Assert.That(actor.transform.position.x, Is.EqualTo(point.position.x).Within(0.001f));
        Vector3 position = actor.transform.position;
        yield return new WaitForSecondsRealtime(0.3f);
        Assert.That(actor.transform.position, Is.EqualTo(position));
        Assert.That(player.enabled, Is.True);
    }

    private GameObject Child(string name, Vector3 position)
    {
        GameObject child = new GameObject(name);
        child.transform.SetParent(root.transform);
        child.transform.position = position;
        return child;
    }
}
