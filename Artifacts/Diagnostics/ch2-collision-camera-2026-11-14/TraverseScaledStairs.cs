using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Newtonsoft.Json;
using StarterAssets;
using UnityEngine;

public static class TraverseScaledStairs
{
    public static async Task<object> Run(bool ascend)
    {
        if (!Application.isPlaying) { throw new InvalidOperationException("Requires the agent-owned Play session."); }
        ThirdPersonController player = UnityEngine.Object.FindAnyObjectByType<ThirdPersonController>();
        StarterAssetsInputs input = player.GetComponent<StarterAssetsInputs>();
        MovementMotor motor = player.Motor;
        bool analog = input.analogMovement;
        float inputMagnitude = Mathf.Min(1f, 1f / Mathf.Max(0.01f, player.CurrentMoveSpeed));
        Vector3[] targets = ascend ? new[] {
            new Vector3(-2.6698f, 0f, -4.736f), new Vector3(-2.6698f, 0f, -5.84452f), new Vector3(0.1f, 0f, -5.84452f)
        } : new[] {
            new Vector3(-2.6698f, 0f, -5.84452f), new Vector3(-2.6698f, 0f, -4.736f), new Vector3(-2.6698f, 0f, -2.4f)
        };
        List<object> segments = new List<object>();
        bool passed = true;
        try
        {
            if (ascend)
            {
                motor.Teleport(new Vector3(-2.6698f, 0.14f, -2.4f), Quaternion.Euler(0f, 180f, 0f));
                player.ResetVerticalVelocity();
            }
            input.analogMovement = true;
            foreach (Vector3 target in targets)
            {
                float start = Time.unscaledTime;
                float remaining = float.PositiveInfinity;
                while (Time.unscaledTime - start < 7f)
                {
                    Vector3 delta = target - motor.Position;
                    delta.y = 0f;
                    remaining = delta.magnitude;
                    if (remaining <= 0.065f) { break; }
                    Vector3 local = Quaternion.Euler(0f, -player.GetMovementReferenceYaw(), 0f) * delta.normalized;
                    input.MoveInput(new Vector2(local.x, local.z) * inputMagnitude);
                    await Task.Delay(20);
                }
                input.MoveInput(Vector2.zero);
                bool reached = remaining <= 0.065f;
                segments.Add(new { target = new[] { target.x, target.z }, reached, remaining,
                    position = new[] { motor.Position.x, motor.Position.y, motor.Position.z }, motor.Grounded });
                if (!reached) { passed = false; break; }
            }
            await Task.Delay(200);
            object result = new { ascend, passed, segments, finalGrounded = motor.Grounded,
                finalPosition = new[] { motor.Position.x, motor.Position.y, motor.Position.z } };
            File.WriteAllText("Temp/ChapterTwoMapScale/stairs-" + (ascend ? "up" : "down") + ".json", JsonConvert.SerializeObject(result, Formatting.Indented));
            return result;
        }
        finally
        {
            input.MoveInput(Vector2.zero);
            input.analogMovement = analog;
        }
    }
}
