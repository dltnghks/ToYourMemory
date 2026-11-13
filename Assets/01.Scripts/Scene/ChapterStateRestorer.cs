using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(1000)]
[DisallowMultipleComponent]
public sealed class ChapterStateRestorer : MonoBehaviour
{
    private readonly Collider[] overlaps = new Collider[64];
    private readonly RaycastHit[] groundHits = new RaycastHit[32];
    private void Start()
    {
        ChapterSceneBindings bindings = GetComponent<ChapterSceneBindings>();
        if (bindings == null)
        {
            return;
        }

        try
        {
            ApplyState(bindings, GameServices.Save != null ? GameServices.Save.GetWorld(bindings.SceneId) : null, GameServices.Save != null && GameServices.Save.IsRestoring ? GameServices.Save.PendingPlayer : null);
            bindings.SetFrozen(false);
            bindings.IsReady = true;
        }
        catch (Exception exception)
        {
            bindings.RestoreError = exception.Message;
            Debug.LogError("Chapter restore failed: " + exception.Message, this);
        }
    }

    public void ApplyState(ChapterSceneBindings bindings, GameSaveData.ChapterWorld world, GameSaveData.PlayerPose playerPose)
    {
        if (bindings.Player == null || bindings.FallbackSpawn == null)
        {
            throw new InvalidOperationException("Chapter player or fallback spawn is missing.");
        }

        HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (SaveableWorldTransform target in bindings.MovableObjects)
        {
            if (target == null || string.IsNullOrWhiteSpace(target.ObjectId) || !ids.Add(target.ObjectId))
            {
                throw new InvalidOperationException("Invalid world object save binding.");
            }

            if (world == null)
            {
                continue;
            }

            foreach (GameSaveData.WorldPose pose in world.objects)
            {
                if (pose.objectId == target.ObjectId)
                {
                    target.ApplyState(pose);
                    break;
                }
            }
        }

        Physics.SyncTransforms();
        if (playerPose == null)
        {
            return;
        }

        if (playerPose.sceneId != bindings.SceneId)
        {
            throw new InvalidOperationException("Player pose belongs to another scene.");
        }

        Vector3 position = playerPose.position;
        Quaternion rotation = playerPose.rotation;
        if (!IsSafe(bindings.Player, position, rotation))
        {
            position = bindings.FallbackSpawn.position;
            rotation = bindings.FallbackSpawn.rotation;
            if (!IsSafe(bindings.Player, position, rotation))
            {
                throw new InvalidOperationException("플레이어를 복귀시킬 안전한 위치가 없습니다.");
            }
        }

        MovementMotor motor = bindings.PlayerMotor;
        if (motor != null && motor.Controlled)
        {
            motor.Teleport(position, rotation);
        }
        else
        {
            bool enabled = bindings.Player.enabled;
            bindings.Player.enabled = false;
            bindings.Player.transform.SetPositionAndRotation(position, rotation);
            bindings.Player.enabled = enabled;
        }
        Physics.SyncTransforms();
    }

    private bool IsSafe(CharacterController player, Vector3 position, Quaternion rotation)
    {
        Vector3 scale = player.transform.lossyScale;
        MovementMotor motor = player.GetComponent<StarterAssets.ThirdPersonController>()?.Motor;
        bool controlled = motor != null && motor.Controlled;
        float radius = (controlled ? motor.CapsuleRadius : player.radius) * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        float height = Mathf.Max((controlled ? motor.CapsuleHeight : player.height) * Mathf.Abs(scale.y), radius * 2f);
        Vector3 center = position + rotation * Vector3.Scale(controlled ? motor.CapsuleCenter : player.center, scale);
        Vector3 bottom = center - Vector3.up * (height * 0.5f - radius);
        Vector3 top = center + Vector3.up * (height * 0.5f - radius);
        int count = Physics.OverlapCapsuleNonAlloc(bottom, top, Mathf.Max(0.01f, radius - 0.025f), overlaps, ~0, QueryTriggerInteraction.Ignore);
        if (count == overlaps.Length)
        {
            return false;
        }

        for (int i = 0; i < count; i++)
        {
            if (!overlaps[i].transform.IsChildOf(player.transform))
            {
                return false;
            }
        }

        count = Physics.RaycastNonAlloc(center, Vector3.down, groundHits, height * 0.5f + 0.5f, ~0, QueryTriggerInteraction.Ignore);
        if (count == groundHits.Length)
        {
            return false;
        }

        for (int i = 0; i < count; i++)
        {
            if (!groundHits[i].transform.IsChildOf(player.transform) && groundHits[i].normal.y >= Mathf.Cos((controlled ? motor.SlopeLimit : player.slopeLimit) * Mathf.Deg2Rad))
            {
                return true;
            }
        }

        return false;
    }
}
