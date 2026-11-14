using System;
using UnityEngine;

[Serializable]
public sealed class MirrorPuzzleLayoutSettings
{
    [SerializeField] private Vector3 environmentPosition;
    [SerializeField] private Vector3 numberPosition;
    [SerializeField] private Vector3 numberScale;
    [SerializeField] private Vector3 markingPosition;
    [SerializeField] private Vector3 markingScale;
    [SerializeField] private int markingSchemaVersion;
    [SerializeField] private Vector3 linePosition;
    [SerializeField] private Vector3 lineRotation;
    [SerializeField] private Vector3 lineScale;
    [SerializeField] private Vector3 dotPosition;
    [SerializeField] private Vector3 dotRotation;
    [SerializeField] private Vector3 dotScale;
    [SerializeField] private float reflectionFieldOfView;

    public Vector3 EnvironmentPosition { get => environmentPosition; set => environmentPosition = value; }
    public Vector3 NumberPosition { get => numberPosition; set => numberPosition = value; }
    public Vector3 NumberScale { get => numberScale; set => numberScale = value; }
    public Vector3 MarkingPosition { get => markingPosition; set => markingPosition = value; }
    public Vector3 MarkingScale { get => markingScale; set => markingScale = value; }
    public int MarkingSchemaVersion { get => markingSchemaVersion; set => markingSchemaVersion = value; }
    public Vector3 LinePosition { get => linePosition; set => linePosition = value; }
    public Vector3 LineRotation { get => lineRotation; set => lineRotation = value; }
    public Vector3 LineScale { get => lineScale; set => lineScale = value; }
    public Vector3 DotPosition { get => dotPosition; set => dotPosition = value; }
    public Vector3 DotRotation { get => dotRotation; set => dotRotation = value; }
    public Vector3 DotScale { get => dotScale; set => dotScale = value; }
    public float ReflectionFieldOfView { get => reflectionFieldOfView; set => reflectionFieldOfView = value; }

    public void Validate()
    {
        ValidateVector(environmentPosition);
        ValidateVector(numberPosition);
        ValidateVector(numberScale);
        ValidateVector(markingPosition);
        ValidateVector(markingScale);
        ValidateVector(linePosition);
        ValidateVector(lineRotation);
        ValidateVector(lineScale);
        ValidateVector(dotPosition);
        ValidateVector(dotRotation);
        ValidateVector(dotScale);
        ValidateFloat(reflectionFieldOfView);
        if (reflectionFieldOfView < 1f || reflectionFieldOfView > 60f)
        {
            throw new InvalidOperationException("FOV 값을 허용 범위 안으로 설정해주세요.");
        }
    }

    public void CopyMarkingSettingsFrom(MirrorPuzzleLayoutSettings source)
    {
        markingSchemaVersion = source.markingSchemaVersion;
        linePosition = source.linePosition;
        lineRotation = source.lineRotation;
        lineScale = source.lineScale;
        dotPosition = source.dotPosition;
        dotRotation = source.dotRotation;
        dotScale = source.dotScale;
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
