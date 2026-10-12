using UnityEngine;

public static class MirrorReflectionCamera
{
    public static void UpdatePose(Camera viewer, Camera reflection, Transform mirror)
    {
        Vector3 normal = -mirror.forward;
        Vector3 offset = viewer.transform.position - mirror.position;
        Vector3 position = mirror.position + Vector3.Reflect(offset, normal);
        Vector3 forward = Vector3.Reflect(viewer.transform.forward, normal);
        Vector3 up = Vector3.Reflect(viewer.transform.up, normal);
        reflection.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, up));

        // Reject geometry on the virtual camera's side of the glass.
        reflection.ResetProjectionMatrix();
        Matrix4x4 view = reflection.worldToCameraMatrix;
        Vector3 cameraPoint = view.MultiplyPoint(mirror.position + normal * 0.02f);
        Vector3 cameraNormal = view.MultiplyVector(normal).normalized;
        Vector4 clipPlane = new Vector4(cameraNormal.x, cameraNormal.y, cameraNormal.z,
            -Vector3.Dot(cameraPoint, cameraNormal));
        reflection.projectionMatrix = reflection.CalculateObliqueMatrix(clipPlane);
    }
}
