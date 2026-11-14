using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using StarterAssets;
using UnityEngine;

public static class ProbeBlockGrounding
{
    public static async Task<object> Run(string stage)
    {
        if (!Application.isPlaying)
        {
            throw new InvalidOperationException("Requires the agent-owned Play session.");
        }
        ThirdPersonController player = UnityEngine.Object.FindAnyObjectByType<ThirdPersonController>();
        Transform block = GameObject.Find("CH02_Map/RoomGeometry/CH02_PROP_Block").transform;
        Bounds bounds = block.GetComponent<Renderer>().bounds;
        float x = Mathf.Lerp(bounds.min.x, bounds.max.x, 2f / 3f);
        float z = Mathf.Lerp(bounds.min.z, bounds.max.z, 0.5f);
        MovementMotor motor = player.Motor;
        player.GetComponent<StarterAssetsInputs>().MoveInput(Vector2.zero);
        motor.Teleport(new Vector3(x, bounds.max.y + 0.25f, z), Quaternion.identity);
        player.ResetVerticalVelocity();
        await Task.Delay(1200);
        Physics.SyncTransforms();
        Collider support = block.GetComponentsInChildren<Collider>(true).Single();
        support.Raycast(new Ray(new Vector3(x, bounds.max.y + 1f, z), Vector3.down), out RaycastHit hit, 2f);
        float visualMinimum = float.PositiveInfinity;
        foreach (SkinnedMeshRenderer renderer in player.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            Mesh baked = new Mesh();
            try
            {
                renderer.BakeMesh(baked);
                foreach (Vector3 vertex in baked.vertices)
                {
                    visualMinimum = Mathf.Min(visualMinimum, renderer.transform.TransformPoint(vertex).y);
                }
            }
            finally
            {
                UnityEngine.Object.Destroy(baked);
            }
        }
        object report = new
        {
            stage,
            motor.Grounded,
            motor.SkinWidth,
            position = new[] { motor.Position.x, motor.Position.y, motor.Position.z },
            physicsFootY = motor.Bounds.min.y,
            visualMinimumY = visualMinimum,
            supportY = hit.point.y,
            colliderType = support.GetType().Name,
            physicsGap = motor.Bounds.min.y - hit.point.y
        };
        File.WriteAllText("Artifacts/Diagnostics/ch2-block-grounding-2026-11-14/" + stage + ".json",
            JsonConvert.SerializeObject(report, Formatting.Indented));
        return report;
    }
}
