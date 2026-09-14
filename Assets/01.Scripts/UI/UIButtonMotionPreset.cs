using DG.Tweening;
using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/UI/Button Motion Preset", fileName = "UIButtonMotionPreset")]
public sealed class UIButtonMotionPreset : ScriptableObject
{
    [Header("Scale")]
    [SerializeField, Min(0f)] private float hoverScale = 1.04f;
    [SerializeField, Min(0f)] private float pressedScale = 0.96f;
    [SerializeField, Min(0f)] private float transitionDuration = 0.1f;
    [SerializeField] private Ease transitionEase = Ease.OutQuad;

    [Header("Click")]
    [SerializeField] private Vector3 clickPunch = new Vector3(0.06f, 0.06f, 0f);
    [SerializeField, Min(0f)] private float clickPunchDuration = 0.14f;
    [SerializeField, Range(0, 20)] private int clickPunchVibrato = 8;
    [SerializeField, Range(0f, 1f)] private float clickPunchElasticity = 0.7f;
    [SerializeField] private SoundId clickSoundId = SoundId.None;

    [Header("Time")]
    [SerializeField] private bool useUnscaledTime = true;

    public float HoverScale => hoverScale;
    public float PressedScale => pressedScale;
    public float TransitionDuration => transitionDuration;
    public Ease TransitionEase => transitionEase;
    public Vector3 ClickPunch => clickPunch;
    public float ClickPunchDuration => clickPunchDuration;
    public int ClickPunchVibrato => clickPunchVibrato;
    public float ClickPunchElasticity => clickPunchElasticity;
    public SoundId ClickSoundId => clickSoundId;
    public bool UseUnscaledTime => useUnscaledTime;
}