using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public sealed class MirrorReflectionCameraTests
{
    private GameObject sourceObject;
    private GameObject reflectionObject;

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(sourceObject);
        Object.DestroyImmediate(reflectionObject);
    }

    [Test]
    public void Atmosphere_FollowsChapterCameraWithoutChangingReflectionPoseOrProjection()
    {
        Camera source = CreateCamera("Chapter camera", out sourceObject);
        Camera reflection = CreateCamera("Reflection camera", out reflectionObject);
        UniversalAdditionalCameraData sourceData = source.GetComponent<UniversalAdditionalCameraData>();
        UniversalAdditionalCameraData reflectionData = reflection.GetComponent<UniversalAdditionalCameraData>();
        source.allowHDR = false;
        sourceData.renderPostProcessing = true;
        sourceData.volumeLayerMask = 1 << 8;
        reflection.transform.position = new Vector3(10000f, -10000f, 10000f);
        reflection.fieldOfView = 16f;
        reflection.cullingMask = 1;

        MirrorReflectionCamera.MatchAtmosphere(reflection, source);

        Assert.That(reflection.allowHDR, Is.False);
        Assert.That(reflectionData.renderPostProcessing, Is.True);
        Assert.That(reflectionData.volumeLayerMask.value, Is.EqualTo(1 << 8));
        Assert.That(reflectionData.volumeTrigger, Is.SameAs(source.transform));
        Assert.That(reflection.transform.position, Is.EqualTo(new Vector3(10000f, -10000f, 10000f)));
        Assert.That(reflection.fieldOfView, Is.EqualTo(16f));
        Assert.That(reflection.cullingMask, Is.EqualTo(1));

        sourceData.renderPostProcessing = false;
        sourceData.volumeTrigger = source.transform;
        MirrorReflectionCamera.MatchAtmosphere(reflection, source);
        Assert.That(reflectionData.renderPostProcessing, Is.False);
        Assert.That(sourceData.volumeTrigger, Is.SameAs(source.transform));
    }

    [Test]
    public void Atmosphere_WithoutChapterCameraPreservesAuthoredFallback()
    {
        Camera reflection = CreateCamera("Reflection camera", out reflectionObject);
        UniversalAdditionalCameraData data = reflection.GetComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.volumeLayerMask = 1;

        MirrorReflectionCamera.MatchAtmosphere(reflection, null);

        Assert.That(data.renderPostProcessing, Is.True);
        Assert.That(data.volumeLayerMask.value, Is.EqualTo(1));
        Assert.That(data.volumeTrigger, Is.Null);
    }

    private static Camera CreateCamera(string name, out GameObject owner)
    {
        owner = new GameObject(name, typeof(Camera), typeof(UniversalAdditionalCameraData));
        Camera camera = owner.GetComponent<Camera>();
        camera.enabled = false;
        return camera;
    }
}
