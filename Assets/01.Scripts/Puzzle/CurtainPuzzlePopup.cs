using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class CurtainPuzzlePopup : PuzzlePopupBase, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Header("Curtain Puzzle")]
    [SerializeField] private RectTransform puzzleArea;
    [SerializeField] private RectTransform leftCurtain;
    [SerializeField] private RectTransform rightCurtain;
    [SerializeField] private RectTransform[] curtainStrips;
    [SerializeField] private RectTransform curtainHandle;
    [SerializeField] private Image lightImage;
    [SerializeField] private CanvasGroup lightCanvasGroup;
    [SerializeField] private TMP_Text progressText;

    [Header("Tuning")]
    [Min(1f)]
    [SerializeField] private float dragPixelsToComplete = 320f;
    [Min(0f)]
    [SerializeField] private float curtainTravel = 240f;
    [SerializeField] private bool requireLowerLeftStart = true;
    [SerializeField] private Vector2 lowerLeftStartZoneSize = new Vector2(220f, 160f);
    [Range(0.1f, 1f)]
    [SerializeField] private float completeThreshold = 0.95f;
    [Range(0f, 1f)]
    [SerializeField] private float minimumLightAlpha = 0.05f;
    [Range(0f, 1f)]
    [SerializeField] private float maximumLightAlpha = 0.9f;

    [Header("Curtain Feel")]
    [SerializeField] private bool generateStripsWhenMissing = true;
    [Range(3, 16)]
    [SerializeField] private int generatedStripCount = 8;
    [Range(0f, 1f)]
    [SerializeField] private float stripLagStrength = 0.45f;
    [Min(0f)]
    [SerializeField] private float stripWaveAmplitude = 14f;
    [Range(0f, 0.35f)]
    [SerializeField] private float stripScaleCompression = 0.12f;
    [Min(0f)]
    [SerializeField] private float handleBobAmplitude = 10f;

    private Vector2 leftCurtainStartPosition;
    private Vector2 rightCurtainStartPosition;
    private Vector2 handleStartPosition;
    private Vector2[] stripStartPositions;
    private Vector3[] stripStartScales;
    private bool hasCachedCurtainPositions;
    private bool isDraggingCurtain;
    private float openProgress;

    protected override void Awake()
    {
        base.Awake();
        EnsureGeneratedCurtainPieces();
        CacheCurtainPositions();
        SetOpenProgress(0f);
    }

    protected override void OnPuzzleInitialized(PuzzleController controller)
    {
        base.OnPuzzleInitialized(controller);

        float initialProgress = controller != null && controller.State == PuzzleState.Completed ? 1f : 0f;
        SetOpenProgress(initialProgress);
    }

    protected override void OnShow()
    {
        base.OnShow();
        EnsureGeneratedCurtainPieces();
        CacheCurtainPositions();
        UpdateVisuals();
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (!CanDrag())
        {
            return;
        }

        isDraggingCurtain = IsValidDragStart(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!CanDrag() || !isDraggingCurtain)
        {
            return;
        }

        float pullDelta = eventData.delta.x;
        if (Mathf.Approximately(pullDelta, 0f))
        {
            return;
        }

        SetOpenProgress(openProgress + pullDelta / dragPixelsToComplete);
        TryComplete();
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        isDraggingCurtain = false;
        TryComplete();
    }

    private bool CanDrag()
    {
        return Controller != null && Controller.State == PuzzleState.InProgress;
    }

    private RectTransform GetPuzzleArea()
    {
        if (puzzleArea != null)
        {
            return puzzleArea;
        }

        return transform as RectTransform;
    }

    private bool IsValidDragStart(PointerEventData eventData)
    {
        if (!requireLowerLeftStart)
        {
            return true;
        }

        RectTransform area = GetPuzzleArea();
        if (area == null)
        {
            return eventData.position.x <= lowerLeftStartZoneSize.x && eventData.position.y <= lowerLeftStartZoneSize.y;
        }

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, eventData.position, eventData.pressEventCamera, out Vector2 localPoint))
        {
            return false;
        }

        Rect rect = area.rect;
        float leftLimit = rect.xMin + lowerLeftStartZoneSize.x;
        float bottomLimit = rect.yMin + lowerLeftStartZoneSize.y;
        return localPoint.x <= leftLimit && localPoint.y <= bottomLimit;
    }

    private void EnsureGeneratedCurtainPieces()
    {
        if (HasCurtainStrips() || leftCurtain == null || !generateStripsWhenMissing)
        {
            return;
        }

        Image sourceImage = leftCurtain.GetComponent<Image>();
        Color baseColor = sourceImage != null ? sourceImage.color : new Color(0.42f, 0.06f, 0.09f, 1f);
        Sprite sprite = sourceImage != null ? sourceImage.sprite : null;

        int stripCount = Mathf.Max(3, generatedStripCount);
        curtainStrips = new RectTransform[stripCount];
        for (int i = 0; i < stripCount; i++)
        {
            GameObject stripObject = new GameObject($"CurtainStrip_{i:00}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            RectTransform strip = stripObject.GetComponent<RectTransform>();
            strip.SetParent(leftCurtain, false);

            float minX = (float)i / stripCount;
            float maxX = (float)(i + 1) / stripCount;
            strip.anchorMin = new Vector2(minX, 0f);
            strip.anchorMax = new Vector2(maxX, 1f);
            strip.offsetMin = Vector2.zero;
            strip.offsetMax = Vector2.zero;
            strip.pivot = new Vector2(0.5f, 0.5f);

            Image stripImage = stripObject.GetComponent<Image>();
            stripImage.sprite = sprite;
            stripImage.type = Image.Type.Simple;
            stripImage.raycastTarget = false;
            stripImage.color = GetStripColor(baseColor, i);
            curtainStrips[i] = strip;
        }

        if (sourceImage != null)
        {
            Color transparent = sourceImage.color;
            transparent.a = 0f;
            sourceImage.color = transparent;
            sourceImage.raycastTarget = true;
        }

        EnsureGeneratedHandle(baseColor);
    }

    private void EnsureGeneratedHandle(Color baseColor)
    {
        if (curtainHandle != null || leftCurtain == null)
        {
            return;
        }

        GameObject handleObject = new GameObject("CurtainHandle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        curtainHandle = handleObject.GetComponent<RectTransform>();
        curtainHandle.SetParent(leftCurtain, false);
        curtainHandle.anchorMin = new Vector2(0f, 0f);
        curtainHandle.anchorMax = new Vector2(0f, 0f);
        curtainHandle.anchoredPosition = new Vector2(42f, 42f);
        curtainHandle.sizeDelta = new Vector2(54f, 54f);
        curtainHandle.pivot = new Vector2(0.5f, 0.5f);

        Image handleImage = handleObject.GetComponent<Image>();
        handleImage.color = Color.Lerp(baseColor, new Color(0.95f, 0.78f, 0.42f, 1f), 0.45f);
        handleImage.raycastTarget = true;
    }

    private Color GetStripColor(Color baseColor, int index)
    {
        float shade = index % 2 == 0 ? 1.08f : 0.82f;
        return new Color(
            Mathf.Clamp01(baseColor.r * shade),
            Mathf.Clamp01(baseColor.g * shade),
            Mathf.Clamp01(baseColor.b * shade),
            baseColor.a);
    }

    private bool HasCurtainStrips()
    {
        return curtainStrips != null && curtainStrips.Length > 0;
    }

    private void CacheCurtainPositions()
    {
        if (hasCachedCurtainPositions)
        {
            return;
        }

        if (leftCurtain != null)
        {
            leftCurtainStartPosition = leftCurtain.anchoredPosition;
        }

        if (rightCurtain != null)
        {
            rightCurtainStartPosition = rightCurtain.anchoredPosition;
        }

        if (curtainHandle != null)
        {
            handleStartPosition = curtainHandle.anchoredPosition;
        }

        CacheStripPositions();
        hasCachedCurtainPositions = true;
    }

    private void CacheStripPositions()
    {
        if (!HasCurtainStrips())
        {
            stripStartPositions = null;
            stripStartScales = null;
            return;
        }

        stripStartPositions = new Vector2[curtainStrips.Length];
        stripStartScales = new Vector3[curtainStrips.Length];
        for (int i = 0; i < curtainStrips.Length; i++)
        {
            if (curtainStrips[i] == null)
            {
                continue;
            }

            stripStartPositions[i] = curtainStrips[i].anchoredPosition;
            stripStartScales[i] = curtainStrips[i].localScale;
        }
    }

    private void SetOpenProgress(float progress)
    {
        openProgress = Mathf.Clamp01(progress);
        UpdateVisuals();
    }

    private void UpdateVisuals()
    {
        float easedProgress = Mathf.SmoothStep(0f, 1f, openProgress);

        if (HasCurtainStrips() && stripStartPositions != null)
        {
            UpdateCurtainStrips(easedProgress);
        }
        else if (leftCurtain != null)
        {
            leftCurtain.anchoredPosition = leftCurtainStartPosition + Vector2.right * curtainTravel * easedProgress;
        }

        if (rightCurtain != null)
        {
            rightCurtain.anchoredPosition = rightCurtainStartPosition + Vector2.right * curtainTravel * easedProgress;
        }

        if (curtainHandle != null)
        {
            float bob = Mathf.Sin(easedProgress * Mathf.PI) * handleBobAmplitude;
            curtainHandle.anchoredPosition = handleStartPosition + new Vector2(curtainTravel * easedProgress, bob);
        }

        float lightAlpha = Mathf.Lerp(minimumLightAlpha, maximumLightAlpha, easedProgress);
        if (lightCanvasGroup != null)
        {
            lightCanvasGroup.alpha = lightAlpha;
        }

        if (lightImage != null)
        {
            Color color = lightImage.color;
            color.a = lightAlpha;
            lightImage.color = color;
        }

        if (progressText != null)
        {
            progressText.text = $"{Mathf.RoundToInt(openProgress * 100f)}%";
        }

        RefreshCommonState();
    }

    private void UpdateCurtainStrips(float easedProgress)
    {
        int lastIndex = Mathf.Max(1, curtainStrips.Length - 1);
        for (int i = 0; i < curtainStrips.Length; i++)
        {
            RectTransform strip = curtainStrips[i];
            if (strip == null)
            {
                continue;
            }

            float stripRatio = (float)i / lastIndex;
            float lag = Mathf.Lerp(1f, 1f - stripLagStrength, stripRatio);
            float wave = Mathf.Sin(easedProgress * Mathf.PI * 1.2f + stripRatio * Mathf.PI * 2f) * stripWaveAmplitude * easedProgress;
            float compression = 1f - stripScaleCompression * (1f - stripRatio) * easedProgress;

            strip.anchoredPosition = stripStartPositions[i] + new Vector2(curtainTravel * easedProgress * lag, wave);
            strip.localScale = new Vector3(stripStartScales[i].x * compression, stripStartScales[i].y, stripStartScales[i].z);
        }
    }

    private void TryComplete()
    {
        if (Controller == null || Controller.State != PuzzleState.InProgress || openProgress < completeThreshold)
        {
            return;
        }

        SetOpenProgress(1f);
        CompletePuzzle();
    }
}