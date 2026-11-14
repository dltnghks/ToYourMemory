using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class VerifyGrabJump
{
    private const string Output = "Artifacts/Diagnostics/grab-jump-block-2026-11-14/";
    private const string Key = "ToYourMemory.GrabJumpVerification";

    public static object Prepare()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
        {
            throw new InvalidOperationException("Preserve user Play and unsaved scenes.");
        }
        File.WriteAllText(Output + "original-scenes.json", JsonConvert.SerializeObject(EditorSceneManager.GetSceneManagerSetup()));
        File.WriteAllText(Output + "background.json", JsonConvert.SerializeObject(Application.runInBackground));
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameManager core = new GameObject("GrabJumpVerificationCore").AddComponent<GameManager>();
        SerializedObject settings = new SerializedObject(core);
        settings.FindProperty("loadTitleOnStart").boolValue = false;
        settings.ApplyModifiedPropertiesWithoutUndo();
        core.enabled = false;
        GameObject save = new GameObject("Save");
        save.transform.SetParent(core.transform);
        save.AddComponent<SaveManager>().enabled = false;
        string marker = "GrabJumpVerification_" + Guid.NewGuid().ToString("N");
        new GameObject(marker).transform.SetParent(core.transform);
        SessionState.SetString(Key, marker);
        return marker;
    }

    public static async Task<object> Run()
    {
        string marker = SessionState.GetString(Key, string.Empty);
        if (!Application.isPlaying || GameObject.Find(marker) == null || GameServices.Save.enabled)
        {
            throw new InvalidOperationException("Owned Play with disabled save required.");
        }
        Application.runInBackground = true;
        GameServices.Manager.SetState(GameState.Playing);
        Vector3 origin = new Vector3(720f, 720f, 720f);
        GameObject floor = new GameObject("GrabJumpFloor");
        floor.transform.position = origin - Vector3.up * 0.1f;
        floor.AddComponent<BoxCollider>().size = new Vector3(12f, 0.2f, 12f);
        GameObject player = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/Chapter01/CH01_Player.prefab"));
        GameObject box = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/Chapter01/Gameplay/Movable/CH01_Box01.prefab"));
        try
        {
            ThirdPersonController movement = player.GetComponentInChildren<ThirdPersonController>();
            ForwardInteractionController interaction = movement.GetComponent<ForwardInteractionController>();
            StarterAssetsInputs input = movement.GetComponent<StarterAssetsInputs>();
            movement.GetComponent<UnityEngine.InputSystem.PlayerInput>().enabled = false;
            movement.Motor.Teleport(origin + Vector3.up * 0.05f, Quaternion.identity);
            movement.ResetVerticalVelocity();
            Rigidbody body = box.GetComponent<Rigidbody>();
            body.position = origin + Vector3.forward * 0.5f;
            Physics.SyncTransforms();
            Collider[] colliders = box.GetComponentsInChildren<Collider>().Where(collider => !collider.isTrigger).ToArray();
            Bounds bounds = colliders[0].bounds;
            foreach (Collider collider in colliders) { bounds.Encapsulate(collider.bounds); }
            body.position += Vector3.up * (origin.y + 0.002f - bounds.min.y);
            Physics.SyncTransforms();
            await Task.Delay(700);
            FieldInfo held = typeof(ForwardInteractionController).GetField("forwardInteractionHeld", BindingFlags.Instance | BindingFlags.NonPublic);
            held.SetValue(interaction, true);
            await Task.Delay(200);
            bool grabbed = interaction.IsGrabbing;
            input.JumpInput(true);
            await Task.Delay(180);
            bool blocksHeldJump = !movement.IsJumping && movement.Motor.VerticalVelocity <= 0.1f;
            input.JumpInput(false);
            input.JumpInput(true);
            input.JumpInput(false);
            await Task.Delay(100);
            bool blocksTappedJump = !movement.IsJumping && movement.Motor.VerticalVelocity <= 0.1f;
            Vector3 playerStart = movement.Motor.Position;
            Vector3 boxStart = body.position;
            input.MoveInput(Vector2.right);
            await Task.Delay(350);
            bool horizontalGrabWorks = interaction.IsGrabbing && Vector3.ProjectOnPlane(movement.Motor.Position - playerStart, Vector3.up).magnitude > 0.05f &&
                Vector3.ProjectOnPlane(body.position - boxStart, Vector3.up).magnitude > 0.05f;
            input.MoveInput(Vector2.zero);
            input.JumpInput(true);
            held.SetValue(interaction, false);
            await Task.Delay(100);
            bool noJumpOnRelease = !interaction.IsGrabbing && !movement.IsJumping && movement.Motor.VerticalVelocity <= 0.1f;
            input.JumpInput(false);
            input.JumpInput(true);
            await Task.Delay(80);
            bool freshPressJumps = movement.IsJumping && movement.Motor.VerticalVelocity > 0f;
            input.JumpInput(false);
            object report = new
            {
                grabbed,
                blocksHeldJump,
                blocksTappedJump,
                horizontalGrabWorks,
                noJumpOnRelease,
                freshPressJumps,
                saveWriterDisabled = !GameServices.Save.enabled,
                passed = grabbed && blocksHeldJump && blocksTappedJump && horizontalGrabWorks && noJumpOnRelease && freshPressJumps && !GameServices.Save.enabled
            };
            File.WriteAllText(Output + "play.json", JsonConvert.SerializeObject(report, Formatting.Indented));
            return report;
        }
        finally
        {
            UnityEngine.Object.Destroy(player);
            UnityEngine.Object.Destroy(box);
            UnityEngine.Object.Destroy(floor);
        }
    }

    public static object Restore()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { throw new InvalidOperationException("Stop owned Play first."); }
        EditorSceneManager.RestoreSceneManagerSetup(JsonConvert.DeserializeObject<SceneSetup[]>(File.ReadAllText(Output + "original-scenes.json")));
        Application.runInBackground = JsonConvert.DeserializeObject<bool>(File.ReadAllText(Output + "background.json"));
        SessionState.EraseString(Key);
        return new { scene = SceneManager.GetActiveScene().path, dirty = SceneManager.GetActiveScene().isDirty };
    }
}
