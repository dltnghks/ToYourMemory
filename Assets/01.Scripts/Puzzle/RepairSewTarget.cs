using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
[RequireComponent(typeof(RepairCutTarget))]
public sealed class RepairSewTarget : MonoBehaviour, IPointerDownHandler, IPointerClickHandler, IPuzzleItemUseTarget, IPuzzleItemUseSoundTarget
{
    [SerializeField] private RepairCutTarget cutTarget;
    [SerializeField] private ItemDefinition acceptedTool;
    [SerializeField] private UnityEngine.UI.Image garmentImage;
    [SerializeField] private UnityEngine.UI.Image sewingGuideImage;
    [Tooltip("Order: Striped, Dot, Check.")]
    [SerializeField] private Sprite[] completedSprites;

    private RepairPuzzlePopup popup;
    private PuzzleItemUseController itemUseController;
    private bool isComplete;
    private bool canSewOnPointerClick;

    public RepairCutTarget CutTarget => cutTarget;
    public string ProgressId => cutTarget != null ? cutTarget.ProgressId : name;
    public bool IsComplete => isComplete;
    public bool IsReadyToSew => cutTarget != null && cutTarget.IsComplete && !isComplete;
    public bool ConsumeItem => false;
    public SoundId UseSound => SoundId.FabricSew;

    private void Awake()
    {
        RebuildReferences();
    }

    private void OnDisable()
    {
        canSewOnPointerClick = false;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        RebuildReferences();
        // Cutting can finish while the pointer is held. Sewing requires a new press.
        canSewOnPointerClick = (eventData == null || eventData.button == PointerEventData.InputButton.Left) &&
            CanUseItem(itemUseController != null ? itemUseController.SelectedItem : null);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!canSewOnPointerClick || (eventData != null && eventData.button != PointerEventData.InputButton.Left))
        {
            return;
        }

        canSewOnPointerClick = false;
        itemUseController?.TryUseOnTarget(this);
    }

    public bool CanUseItem(ItemDefinition item)
    {
        return isActiveAndEnabled && item != null && item == acceptedTool &&
            GameServices.Inventory != null && GameServices.Inventory.HasItem(item) &&
            popup != null && popup.CanSew(this);
    }

    public bool UseItem(ItemDefinition item)
    {
        return CanUseItem(item) && popup.TryCompleteSew(this);
    }

    internal void CompleteSewing()
    {
        isComplete = true;
        canSewOnPointerClick = false;
        RefreshVisuals();
    }

    internal void ResetSewing()
    {
        isComplete = false;
        canSewOnPointerClick = false;
        sewingGuideImage?.gameObject.SetActive(false);
    }

    internal void RefreshVisuals()
    {
        RebuildReferences();
        bool readyToSew = IsReadyToSew;
        if (sewingGuideImage != null)
        {
            sewingGuideImage.raycastTarget = false;
            sewingGuideImage.gameObject.SetActive(readyToSew);
            if (readyToSew)
            {
                sewingGuideImage.transform.SetAsLastSibling();
            }
        }

        if (garmentImage == null)
        {
            return;
        }

        if (isComplete)
        {
            Sprite completedSprite = GetCompletedSprite();
            if (completedSprite != null)
            {
                garmentImage.sprite = completedSprite;
            }

            garmentImage.raycastTarget = false;
        }
        else if (readyToSew)
        {
            garmentImage.raycastTarget = popup != null && popup.CanSew(this);
        }
    }

    private Sprite GetCompletedSprite()
    {
        if (cutTarget == null || completedSprites == null)
        {
            return null;
        }

        int index;
        switch (cutTarget.AppliedFabricType)
        {
            case FabricType.Striped:
                index = 0;
                break;
            case FabricType.Dot:
                index = 1;
                break;
            case FabricType.Check:
                index = 2;
                break;
            default:
                return null;
        }

        return index < completedSprites.Length ? completedSprites[index] : null;
    }

    private void RebuildReferences()
    {
        cutTarget = cutTarget != null ? cutTarget : GetComponent<RepairCutTarget>();
        popup = popup != null ? popup : GetComponentInParent<RepairPuzzlePopup>();
        itemUseController = itemUseController != null ? itemUseController : GetComponentInParent<PuzzleItemUseController>();
    }
}
