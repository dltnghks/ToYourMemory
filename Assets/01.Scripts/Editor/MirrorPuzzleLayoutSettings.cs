using System;
using UnityEngine;

[Serializable]
public sealed class MirrorPuzzleLayoutSettings
{
    [SerializeField] private Vector3 environmentPosition;
    [SerializeField] private Vector3 cameraPosition;
    [SerializeField] private Vector3 cameraRotation;
    [SerializeField] private Vector3 numberPosition;
    [SerializeField] private Vector3 numberScale;
    [SerializeField] private Vector3 markingPosition;
    [SerializeField] private Vector3 markingScale;
    [SerializeField] private float reflectionFieldOfView;
    [SerializeField] private float cameraFieldOfView;
    [SerializeField] private float initialYaw;

    public Vector3 EnvironmentPosition { get => environmentPosition; set => environmentPosition = value; }
    public Vector3 CameraPosition { get => cameraPosition; set => cameraPosition = value; }
    public Vector3 CameraRotation { get => cameraRotation; set => cameraRotation = value; }
    public Vector3 NumberPosition { get => numberPosition; set => numberPosition = value; }
    public Vector3 NumberScale { get => numberScale; set => numberScale = value; }
    public Vector3 MarkingPosition { get => markingPosition; set => markingPosition = value; }
    public Vector3 MarkingScale { get => markingScale; set => markingScale = value; }
    public float ReflectionFieldOfView { get => reflectionFieldOfView; set => reflectionFieldOfView = value; }
    public float CameraFieldOfView { get => cameraFieldOfView; set => cameraFieldOfView = value; }
    public float InitialYaw { get => initialYaw; set => initialYaw = value; }

    public void Validate()
    {
        ValidateVector(environmentPosition);
        ValidateVector(cameraPosition);
        ValidateVector(cameraRotation);
        ValidateVector(numberPosition);
        ValidateVector(numberScale);
        ValidateVector(markingPosition);
        ValidateVector(markingScale);
        ValidateFloat(initialYaw);
        ValidateFloat(reflectionFieldOfView);
        ValidateFloat(cameraFieldOfView);
        if (reflectionFieldOfView < 1f || reflectionFieldOfView > 60f ||
            cameraFieldOfView < 1f || cameraFieldOfView > 120f)
        {
            throw new InvalidOperationException("FOV 값을 허용 범위 안으로 설정해주세요.");
        }
    }

    private static void ValidateVector(Vector3 value)
    {
        ValidateFloat(value.x);
        ValidateFloat(value.y);
        ValidateFloat(value.z);
    }

    private static void ValidateFloat(float value)
    {
        if (float.IsNaN(value) || float.IsInfinity(value))
        {
            throw new InvalidOperationException("배치 값에는 유한한 숫자를 입력해주세요.");
        }
    }
}
