using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class PuzzleItemUseController : MonoBehaviour
{
    [Header("Item Preview")]
    [Tooltip("Area where the selected item replaces the cursor. Defaults to the puzzle's ContentRoot.")]
    [SerializeField] private RectTransform itemUseArea;
    [SerializeField] private RectTransform previewRoot;
    [SerializeField] private Image previewImage;
    [SerializeField] private PuzzleItemUseAnimator itemUseAnimator;

    [Header("Pointer Indicator")]
    [SerializeField] private Color pointerIndicatorColor = new Color(1f, 1f, 1f, 0.5f);
    [SerializeField] private float pointerIndicatorSize = 36f;
    [SerializeField] private float pointerIndicatorLineWidth = 3f;

    private Canvas previewCanvas;
    private Canvas itemUseCanvas;
    private RectTransform previewCanvasRect;
    private GameObject pointerIndicatorObject;
    private RectTransform pointerIndicatorRect;
    private PuzzleItemUsePointerGraphic pointerIndicatorGraphic;
    private IPuzzleItemUsePointerProvider pointerProvider;
    private PointerEventData pointerEventData;
    private EventSystem pointerEventSystem;
    private readonly List<RaycastResult> pointerRaycasts = new List<RaycastResult>();
    private ItemDefinition selectedItem;
    private PuzzleInventoryIndexItem selectedSlot;
    private bool isUseAnimationPlaying;
    private IPuzzleItemUseTarget activeUseTarget;
    private IDisposable itemUseSound;
    private bool playedUseLoop;

    private InventoryManager Inventory => GameServices.Inventory;

    public ItemDefinition SelectedItem => selectedItem;
    public bool IsUsingItem => selectedItem != null;
    public bool IsUseAnimationPlaying => isUseAnimationPlaying;
    public bool BlocksPuzzleObjectDrag => selectedItem != null && selectedItem.BlockPuzzleObjectDrag;
    public event Action<ItemDefinition> SelectedItemChanged;

    private void Awake()
    {
        RebuildReferences();
        CancelUse();
    }

    private void Update()
    {
        if (isUseAnimationPlaying &&
            !CanUseTarget(activeUseTarget, selectedItem))
        {
            CancelUse();
        }

        if (!IsUsingItem)
        {
            return;
        }

        Vector2 pointerPosition = GetPointerPosition();
        if (isUseAnimationPlaying)
        {
            UpdatePreviewVisibility(pointerPosition);
            return;
        }

        if ((Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
            (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame))
        {
            CancelUse();
            return;
        }

        UpdatePreviewPosition(pointerPosition);
    }

    private void OnDisable()
    {
        CancelUse();
    }

    private void OnDestroy()
    {
        StopItemUseSound();
    }

    public bool BeginUse(InventoryItemStack stack)
    {
        return stack.Item != null && BeginUse(stack.Item);
    }

    public bool ToggleUse(InventoryItemStack stack, PuzzleInventoryIndexItem slot)
    {
        if (slot != null && selectedSlot == slot && selectedItem == stack.Item)
        {
            CancelUse();
            return false;
        }

        ClearSelectedSlot();
        if (!BeginUse(stack))
        {
            return false;
        }

        selectedSlot = slot;
        selectedSlot?.SetSelected(true);
        return true;
    }

    public bool BeginUse(ItemDefinition item)
    {
        RebuildReferences();
        if (item == null || Inventory == null || !Inventory.HasItem(item))
        {
            PlaytestLog.Record(PlaytestEventNames.PuzzleItemSelected, this, result: PlaytestResults.Rejected, reason: PlaytestReasons.ItemNotOwned, itemId: item != null ? item.ItemId : null);
            CancelUse();
            return false;
        }

        SetSelectedItem(item);
        PlaytestLog.Record(PlaytestEventNames.PuzzleItemSelected, this, result: PlaytestResults.Selected, itemId: item.ItemId);
        ShowPreview(item);
        UpdatePreviewPosition(GetPointerPosition());
        return true;
    }

    public void CancelUse()
    {
        StopItemUseSound();
        activeUseTarget = null;
        isUseAnimationPlaying = false;
        itemUseAnimator?.Stop();
        ClearSelectedSlot();
        SetSelectedItem(null);
        HidePreview();
        SetCursorVisibilitySuppressed(false);
    }

    private void SetSelectedItem(ItemDefinition item)
    {
        if (selectedItem == item)
        {
            return;
        }

        selectedItem = item;
        SelectedItemChanged?.Invoke(selectedItem);
    }

    public bool TryUseOnTarget(IPuzzleItemUseTarget target)
    {
        if (isUseAnimationPlaying || !IsUsingItem || !CanUseTarget(target, selectedItem))
        {
            PlaytestLog.Record(PlaytestEventNames.PuzzleItemUse, target as UnityEngine.Object, result: PlaytestResults.Rejected,
                reason: isUseAnimationPlaying ? PlaytestReasons.AnimationInProgress : !IsUsingItem ? PlaytestReasons.NoSelectedItem : PlaytestReasons.TargetUnavailableOrWrongItem,
                itemId: selectedItem != null ? selectedItem.ItemId : null);
            return false;
        }

        ItemDefinition item = selectedItem;
        PlaytestLog.Record(PlaytestEventNames.PuzzleItemUseStarted, target as UnityEngine.Object, itemId: item.ItemId);
        AnimationClip animationClip = item.ItemUseAnimationClip;
        if (animationClip == null)
        {
            CompleteItemUse(target, item);
            return true;
        }

        isUseAnimationPlaying = true;
        activeUseTarget = target;
        if (target is IPuzzleItemUseSoundTarget soundTarget && animationClip.length > 0f &&
            previewImage != null && previewImage.gameObject.activeInHierarchy)
        {
            itemUseSound = GameServices.Audio?.PlayLoop(soundTarget.UseSound);
            playedUseLoop = itemUseSound != null;
        }

        GetItemUseAnimator().Play(previewImage, animationClip, () => CompleteItemUse(target, item));
        return true;
    }

    private void CompleteItemUse(IPuzzleItemUseTarget target, ItemDefinition item)
    {
        bool usedSoundLoop = playedUseLoop;
        StopItemUseSound();
        activeUseTarget = null;
        isUseAnimationPlaying = false;
        if (!IsUsingItem || selectedItem != item || !CanUseTarget(target, item))
        {
            PlaytestLog.Record(PlaytestEventNames.PuzzleItemUse, target as UnityEngine.Object, result: PlaytestResults.Cancelled, reason: PlaytestReasons.ItemOrTargetChanged, itemId: item != null ? item.ItemId : null);
            UpdatePreviewPosition(GetPointerPosition());
            return;
        }

        if (!target.UseItem(item))
        {
            PlaytestLog.Record(PlaytestEventNames.PuzzleItemUse, target as UnityEngine.Object, result: PlaytestResults.Failed, reason: PlaytestReasons.TargetRejected, itemId: item.ItemId);
            UpdatePreviewPosition(GetPointerPosition());
            return;
        }

        if (!usedSoundLoop && target is IPuzzleItemUseSoundTarget soundTarget)
        {
            GameServices.Audio?.Play(soundTarget.UseSound);
        }

        if (target.ConsumeItem && (Inventory == null || !Inventory.UseItem(item)))
        {
            PlaytestLog.Record(PlaytestEventNames.PuzzleItemUse, target as UnityEngine.Object, result: PlaytestResults.Failed, reason: PlaytestReasons.ItemConsumptionFailed, itemId: item.ItemId);
            CancelUse();
            return;
        }

        PlaytestLog.Record(PlaytestEventNames.PuzzleItemUse, target as UnityEngine.Object, result: PlaytestResults.Success, itemId: item.ItemId, quantity: target.ConsumeItem ? 1 : 0);
        if (target.ConsumeItem)
        {
            CancelUse();
            return;
        }

        UpdatePreviewPosition(GetPointerPosition());
    }

    private void StopItemUseSound()
    {
        itemUseSound?.Dispose();
        itemUseSound = null;
        playedUseLoop = false;
    }

    private static bool CanUseTarget(IPuzzleItemUseTarget target, ItemDefinition item)
    {
        if (target == null ||
            (target is Component component && (component == null || !component.gameObject.activeInHierarchy)) ||
            (target is Behaviour behaviour && !behaviour.isActiveAndEnabled))
        {
            return false;
        }

        return target.CanUseItem(item);
    }

    internal void RebindSelectedSlot(PuzzleInventoryIndexItem slot)
    {
        if (selectedSlot != null && selectedSlot != slot)
        {
            selectedSlot.SetSelected(false);
        }

        selectedSlot = slot;
        selectedSlot?.SetSelected(true);
    }

    private void ClearSelectedSlot()
    {
        if (selectedSlot != null)
        {
            selectedSlot.SetSelected(false);
            selectedSlot = null;
        }
    }

    private void ShowPreview(ItemDefinition item)
    {
        ShowPointerIndicator();

        if (previewImage == null)
        {
            return;
        }

        Sprite preview = Inventory != null
            ? Inventory.GetItemStack(item).Preview
            : new InventoryItemStack(item, 1).Preview;
        ItemPreviewTransform settings = item.PreviewTransform;
        previewImage.sprite = preview;
        previewImage.color = new Color(1f, 1f, 1f, settings.alpha);
        previewImage.preserveAspect = true;
        previewImage.raycastTarget = false;
        previewImage.gameObject.SetActive(true);
        previewImage.rectTransform.sizeDelta = settings.sizeDelta;
        previewImage.rectTransform.pivot = settings.pivot;
        previewImage.rectTransform.localScale = settings.localScale;
        previewImage.rectTransform.localRotation = Quaternion.Euler(0f, 0f, settings.rotationZ);
    }

    private void HidePreview()
    {
        pointerIndicatorGraphic?.SetCenterVisible(false);
        if (previewImage != null)
        {
            previewImage.gameObject.SetActive(false);
        }

        if (pointerIndicatorObject != null)
        {
            pointerIndicatorObject.SetActive(false);
        }
    }

    private void UpdatePreviewPosition(Vector2 screenPosition)
    {
        if (!IsUsingItem)
        {
            return;
        }

        UpdatePreviewVisibility(screenPosition);
        if (previewCanvasRect == null)
        {
            return;
        }

        Camera eventCamera = previewCanvas != null && previewCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? previewCanvas.worldCamera
            : null;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                previewCanvasRect,
                screenPosition,
                eventCamera,
                out Vector2 localPoint))
        {
            if (pointerIndicatorRect != null && pointerIndicatorObject != null && pointerIndicatorObject.activeSelf)
            {
                pointerIndicatorRect.anchoredPosition = localPoint;
            }

            if (previewImage != null && previewImage.gameObject.activeSelf)
            {
                previewImage.rectTransform.anchoredPosition = localPoint + GetPointerOffset();
            }
        }
    }

    private void UpdatePreviewVisibility(Vector2 screenPosition)
    {
        Camera eventCamera = itemUseCanvas != null && itemUseCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? itemUseCanvas.worldCamera
            : null;
        bool visible = itemUseArea != null && itemUseArea.gameObject.activeInHierarchy &&
            RectTransformUtility.RectangleContainsScreenPoint(itemUseArea, screenPosition, eventCamera);

        UpdatePointerIndicator(visible, screenPosition);

        // Hiding only the graphics lets an item-use animation finish outside the area.
        if (previewImage != null && previewImage.enabled != visible)
        {
            previewImage.enabled = visible;
        }

        if (pointerIndicatorGraphic != null && pointerIndicatorGraphic.enabled != visible)
        {
            pointerIndicatorGraphic.enabled = visible;
        }

        SetCursorVisibilitySuppressed(visible);
    }

    private void UpdatePointerIndicator(bool visible, Vector2 screenPosition)
    {
        bool showCenter = false;
        if (visible && IsUsingItem && pointerProvider != null)
        {
            GameObject pointerTarget = null;
            if (!isUseAnimationPlaying && EventSystem.current != null)
            {
                if (pointerEventData == null || pointerEventSystem != EventSystem.current)
                {
                    pointerEventSystem = EventSystem.current;
                    pointerEventData = new PointerEventData(EventSystem.current);
                }

                pointerEventData.Reset();
                pointerEventData.position = screenPosition;
                pointerRaycasts.Clear();
                EventSystem.current.RaycastAll(pointerEventData, pointerRaycasts);
                if (pointerRaycasts.Count > 0)
                {
                    pointerTarget = pointerRaycasts[0].gameObject;
                }
            }

            showCenter = pointerProvider.ShouldShowPointerCenter(
                selectedItem, pointerTarget, isUseAnimationPlaying ? activeUseTarget : null);
        }

        pointerIndicatorGraphic?.SetCenterVisible(showCenter);
    }

    private void ShowPointerIndicator()
    {
        if (pointerIndicatorObject != null)
        {
            pointerIndicatorObject.SetActive(true);
        }
    }

    private void SetCursorVisibilitySuppressed(bool suppressed)
    {
        CursorManager cursorManager = GameServices.Cursor;
        if (cursorManager != null)
        {
            cursorManager.SetVisibilitySuppressed(this, suppressed);
        }
    }

    private Vector2 GetPointerOffset()
    {
        return selectedItem != null ? selectedItem.PreviewTransform.pointerOffset : Vector2.zero;
    }

    private Vector2 GetPointerPosition()
    {
        return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
    }

    private void RebuildReferences()
    {
        pointerProvider = GetComponent<IPuzzleItemUsePointerProvider>();
        previewRoot = previewRoot != null ? previewRoot : FindChildComponent<RectTransform>("ItemUsePreviewRoot");
        previewImage = previewImage != null ? previewImage : FindChildComponent<Image>("ItemUsePreview");
        itemUseArea = itemUseArea != null ? itemUseArea : FindChildComponent<RectTransform>("ContentRoot");
        itemUseArea = itemUseArea != null ? itemUseArea : previewRoot;
        itemUseCanvas = itemUseArea != null ? itemUseArea.GetComponentInParent<Canvas>() : null;

        if (previewRoot == null)
        {
            return;
        }

        previewCanvas = previewRoot.GetComponentInParent<Canvas>();
        previewCanvasRect = previewRoot;
        EnsurePointerIndicator();
        itemUseAnimator = itemUseAnimator != null
            ? itemUseAnimator
            : GetComponent<PuzzleItemUseAnimator>();
    }

    private void EnsurePointerIndicator()
    {
        if (pointerIndicatorObject != null || previewRoot == null)
        {
            return;
        }

        pointerIndicatorObject = new GameObject(
            "ItemUsePointerIndicator",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(PuzzleItemUsePointerGraphic));
        pointerIndicatorObject.transform.SetParent(previewRoot, false);
        pointerIndicatorObject.transform.SetAsLastSibling();

        pointerIndicatorRect = pointerIndicatorObject.GetComponent<RectTransform>();
        pointerIndicatorRect.anchorMin = new Vector2(0.5f, 0.5f);
        pointerIndicatorRect.anchorMax = new Vector2(0.5f, 0.5f);
        pointerIndicatorRect.pivot = new Vector2(0.5f, 0.5f);
        pointerIndicatorRect.sizeDelta = new Vector2(pointerIndicatorSize, pointerIndicatorSize);
        pointerIndicatorRect.anchoredPosition = Vector2.zero;
        pointerIndicatorRect.localScale = Vector3.one;
        pointerIndicatorRect.localRotation = Quaternion.identity;

        pointerIndicatorGraphic = pointerIndicatorObject.GetComponent<PuzzleItemUsePointerGraphic>();
        pointerIndicatorGraphic.color = pointerIndicatorColor;
        pointerIndicatorGraphic.raycastTarget = false;
        pointerIndicatorGraphic.SetLineWidth(pointerIndicatorLineWidth);
        pointerIndicatorObject.SetActive(false);
    }

    private PuzzleItemUseAnimator GetItemUseAnimator()
    {
        if (itemUseAnimator == null)
        {
            itemUseAnimator = GetComponent<PuzzleItemUseAnimator>();
        }

        if (itemUseAnimator == null)
        {
            itemUseAnimator = gameObject.AddComponent<PuzzleItemUseAnimator>();
        }

        return itemUseAnimator;
    }


    private T FindChildComponent<T>(string childName) where T : Component
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];
            if (child.name == childName && child.TryGetComponent(out T component))
            {
                return component;
            }
        }

        return null;
    }
}

public interface IPuzzleItemUseTarget
{
    bool ConsumeItem { get; }
    bool CanUseItem(ItemDefinition item);
    bool UseItem(ItemDefinition item);
}

public interface IPuzzleItemUseSoundTarget
{
    SoundId UseSound { get; }
}

public interface IPuzzleItemUsePointerProvider
{
    bool ShouldShowPointerCenter(ItemDefinition item, GameObject pointerTarget, IPuzzleItemUseTarget activeUseTarget);
}
