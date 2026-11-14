using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class MirrorReflectionCamera
{
    public static void MatchAtmosphere(Camera reflection, Camera source)
    {
        if (reflection == null || source == null || reflection == source ||
            !reflection.TryGetComponent(out UniversalAdditionalCameraData reflectionData) ||
            !source.TryGetComponent(out UniversalAdditionalCameraData sourceData))
        {
            return;
        }

        reflection.allowHDR = source.allowHDR;
        reflectionData.renderPostProcessing = sourceData.renderPostProcessing;
        reflectionData.volumeLayerMask = sourceData.volumeLayerMask;
        // The reflected room is offset from the chapter; evaluate local volumes at the player camera.
        reflectionData.volumeTrigger = sourceData.volumeTrigger != null ? sourceData.volumeTrigger : source.transform;
    }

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
