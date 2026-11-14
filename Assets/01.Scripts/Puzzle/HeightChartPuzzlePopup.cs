using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class HeightChartPuzzlePopup : PuzzlePopupBase, IPointerDownHandler, IDragHandler,
    IPointerUpHandler, IEndDragHandler
{
    [Header("Height Chart")]
    [SerializeField] private Image[] dustLayers;

    private const float MinimumHorizontalMovement = 0.5f;
    private const float SoundIdleSeconds = 0.12f;
    private PuzzleItemUseController itemUse;
    private HeightChartDustTarget activeDust;
    private ItemDefinition strokeItem;
    private IDisposable cleaningSound;
    private Vector2 previousPoint;
    private float lastCleanTime;
    private int pointerId;
    private bool hasBrushInput;
    private bool hasPreviousPoint;

    internal bool CanClean => isActiveAndEnabled && IsOpen && Controller != null && Controller.State == PuzzleState.InProgress;

    public int DustLayerCount => dustLayers != null ? dustLayers.Length : 0;

    public bool HasDustRemaining
    {
        get
        {
            if (dustLayers == null)
            {
                return false;
            }

            for (int i = 0; i < dustLayers.Length; i++)
            {
                Image dust = dustLayers[i];
                HeightChartDustTarget target = dust != null ? dust.GetComponent<HeightChartDustTarget>() : null;
                if (dust != null && dust.gameObject.activeSelf && (target == null || target.CleanedFraction < 1f))
                {
                    return true;
                }
            }

            return false;
        }
    }

    protected override void Awake()
    {
        base.Awake();
        RebuildReferences();
        itemUse = GetComponent<PuzzleItemUseController>();
        if (itemUse != null)
        {
            itemUse.SelectedItemChanged -= HandleSelectedItemChanged;
            itemUse.SelectedItemChanged += HandleSelectedItemChanged;
        }

        HeightChartDustTarget[] targets = GetComponentsInChildren<HeightChartDustTarget>(true);
        for (int i = 0; i < targets.Length; i++)
        {
            targets[i].Used -= HandleDustCleaned;
            targets[i].Used += HandleDustCleaned;
        }
    }

    protected override void OnPuzzleInitialized(PuzzleController controller)
    {
        base.OnPuzzleInitialized(controller);
        StopBrushing();
        RebuildReferences();
        foreach (Image dust in dustLayers)
        {
            if (dust == null) { continue; }
            HeightChartDustTarget target = dust.GetComponent<HeightChartDustTarget>();
            bool cleaned = controller != null && (controller.IsSolved ||
                target != null && controller.IsTargetCompleted(target.ProgressId));
            if (target != null)
            {
                target.RestoreCleaning(cleaned);
            }
            else
            {
                dust.gameObject.SetActive(!cleaned);
            }
        }
    }

    public bool RemoveDust(int index)
    {
        if (dustLayers == null || index < 0 || index >= dustLayers.Length)
        {
            return false;
        }

        Image dust = dustLayers[index];
        if (dust == null || !dust.gameObject.activeSelf)
        {
            return false;
        }

        HeightChartDustTarget target = dust.GetComponent<HeightChartDustTarget>();
        if (target != null)
        {
            if (target.CleanedFraction >= 1f) { return false; }
            target.CompleteCleaning();
        }
        else
        {
            dust.gameObject.SetActive(false);
            if (Controller != null && Controller.State == PuzzleState.InProgress && !HasDustRemaining)
            {
                CompletePuzzle();
            }
        }
        return true;
    }

    protected override void OnHide()
    {
        StopBrushing();
        base.OnHide();
    }

    private void OnDisable()
    {
        StopBrushing();
    }

    private void Update()
    {
        if (cleaningSound != null && Time.unscaledTime - lastCleanTime > SoundIdleSeconds)
        {
            StopCleaningSound();
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!IsLeftPointer(eventData) || (hasBrushInput && pointerId != eventData.pointerId) || !CanReceiveBrushInput())
        {
            return;
        }

        StopBrushing();
        if (!IsValidHit(eventData.pointerCurrentRaycast.gameObject))
        {
            return;
        }

        hasBrushInput = true;
        pointerId = eventData.pointerId;
        strokeItem = itemUse.SelectedItem;
        OnDrag(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!IsLeftPointer(eventData) || !hasBrushInput || pointerId != eventData.pointerId)
        {
            return;
        }
        if (!CanReceiveBrushInput() || itemUse.SelectedItem != strokeItem)
        {
            StopBrushing();
            return;
        }

        GameObject hit = eventData.pointerCurrentRaycast.gameObject;
        HeightChartDustTarget nextDust = IsValidHit(hit) ? hit.GetComponentInParent<HeightChartDustTarget>() : null;
        RectTransform dustRect = nextDust != null ? nextDust.transform as RectTransform : null;
        RectTransform rootRect = transform as RectTransform;
        if (nextDust == null || dustRect == null || rootRect == null || !nextDust.CanUseItem(strokeItem) ||
            !RectTransformUtility.RectangleContainsScreenPoint(dustRect, eventData.position, eventData.pressEventCamera) ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRect, eventData.position, eventData.pressEventCamera, out Vector2 point))
        {
            ClearActiveDust();
            return;
        }

        if (nextDust != activeDust || !hasPreviousPoint)
        {
            ClearActiveDust();
            activeDust = nextDust;
            previousPoint = point;
            hasPreviousPoint = true;
            return;
        }

        float distance = Mathf.Abs(point.x - previousPoint.x);
        if (distance < MinimumHorizontalMovement)
        {
            return;
        }
        previousPoint = point;
        if (nextDust.Brush(strokeItem, distance))
        {
            lastCleanTime = Time.unscaledTime;
            if (cleaningSound == null && CanClean && hasBrushInput)
            {
                cleaningSound = GameServices.Audio?.PlayLoop(SoundId.DustClean);
            }
            if (!nextDust.gameObject.activeSelf || nextDust.CleanedFraction >= 1f)
            {
                ClearActiveDust();
            }
        }
        else
        {
            ClearActiveDust();
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        EndBrushInput(eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        EndBrushInput(eventData);
    }

    private void EndBrushInput(PointerEventData eventData)
    {
        if (IsLeftPointer(eventData) && hasBrushInput && pointerId == eventData.pointerId)
        {
            StopBrushing();
        }
    }

    private bool CanReceiveBrushInput()
    {
        return CanClean && itemUse != null && !itemUse.IsUseAnimationPlaying && itemUse.SelectedItem != null &&
            GameServices.Inventory != null && GameServices.Inventory.HasItem(itemUse.SelectedItem);
    }

    private bool IsValidHit(GameObject hit)
    {
        return hit != null && hit.GetComponentInParent<HeightChartPuzzlePopup>() == this &&
            hit.GetComponentInParent<Selectable>() == null && hit.GetComponentInParent<PuzzleInventoryIndexItem>() == null;
    }

    private static bool IsLeftPointer(PointerEventData eventData)
    {
        return eventData != null && eventData.button == PointerEventData.InputButton.Left;
    }

    private void HandleSelectedItemChanged(ItemDefinition item)
    {
        if (item != strokeItem)
        {
            StopBrushing();
        }
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
        {
            StopBrushing();
        }
    }

    private void StopBrushing()
    {
        hasBrushInput = false;
        strokeItem = null;
        ClearActiveDust();
    }

    private void ClearActiveDust()
    {
        activeDust = null;
        hasPreviousPoint = false;
        StopCleaningSound();
    }

    private void StopCleaningSound()
    {
        cleaningSound?.Dispose();
        cleaningSound = null;
    }

    private void RebuildReferences()
    {
        if (dustLayers == null || dustLayers.Length == 0)
        {
            Image[] candidates = GetComponentsInChildren<Image>(true);
            Image[] resolved = new Image[6];
            for (int i = 0; i < candidates.Length; i++)
            {
                Image candidate = candidates[i];
                if (candidate == null || !candidate.name.StartsWith("Dust"))
                {
                    continue;
                }

                if (int.TryParse(candidate.name.Substring(4), out int index) && index > 0 && index <= resolved.Length)
                {
                    resolved[index - 1] = candidate;
                }
            }

            dustLayers = resolved;
        }

        TMP_Text[] textCandidates = GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < textCandidates.Length; i++)
        {
            TMP_Text text = textCandidates[i];
            if (text != null && text.name.StartsWith("Text"))
            {
                text.raycastTarget = false;
            }
        }
    }

    private void HandleDustCleaned(HeightChartDustTarget target)
    {
        if (Controller == null || Controller.State != PuzzleState.InProgress) { return; }
        Controller.SaveTargetProgress(target.ProgressId);
        if (!HasDustRemaining)
        {
            CompletePuzzle();
        }
    }

    private void OnDestroy()
    {
        StopBrushing();
        if (itemUse != null)
        {
            itemUse.SelectedItemChanged -= HandleSelectedItemChanged;
        }
        foreach (HeightChartDustTarget target in GetComponentsInChildren<HeightChartDustTarget>(true))
        {
            target.Used -= HandleDustCleaned;
        }
    }
}
