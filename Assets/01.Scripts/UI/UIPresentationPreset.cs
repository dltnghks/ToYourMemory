using DG.Tweening;
using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/UI/Presentation Preset", fileName = "UIPresentationPreset")]
public sealed class UIPresentationPreset : ScriptableObject
{
    [Header("Enter")]
    [SerializeField, Range(0f, 1f)] private float enterAlpha = 0f;
    [SerializeField] private Vector3 enterScale = new Vector3(0.94f, 0.94f, 1f);
    [SerializeField] private Vector2 enterAnchoredPositionOffset;
    [SerializeField, Min(0f)] private float enterDuration = 0.18f;
    [SerializeField] private Ease enterEase = Ease.OutCubic;

    [Header("Exit")]
    [SerializeField, Range(0f, 1f)] private float exitAlpha = 0f;
    [SerializeField] private Vector3 exitScale = new Vector3(0.96f, 0.96f, 1f);
    [SerializeField] private Vector2 exitAnchoredPositionOffset;
    [SerializeField, Min(0f)] private float exitDuration = 0.14f;
    [SerializeField] private Ease exitEase = Ease.InCubic;

    [Header("Time")]
    [SerializeField] private bool useUnscaledTime = true;

    public float EnterAlpha => enterAlpha;
    public Vector3 EnterScale => enterScale;
    public Vector2 EnterAnchoredPositionOffset => enterAnchoredPositionOffset;
    public float EnterDuration => enterDuration;
    public Ease EnterEase => enterEase;
    public float ExitAlpha => exitAlpha;
    public Vector3 ExitScale => exitScale;
    public Vector2 ExitAnchoredPositionOffset => exitAnchoredPositionOffset;
    public float ExitDuration => exitDuration;
    public Ease ExitEase => exitEase;
    public bool UseUnscaledTime => useUnscaledTime;
}