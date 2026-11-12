using System;
using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public sealed class HeightChartDustTarget : MonoBehaviour, IPointerClickHandler, IPuzzleItemUseTarget, IPuzzleItemUseSoundTarget
{
    [SerializeField] private string progressId;
    [SerializeField] private ItemDefinition acceptedItem;
    [SerializeField] private bool consumeItem = true;
    [SerializeField] private bool hideAfterUse = true;

    public bool ConsumeItem => consumeItem;
    public string ProgressId => progressId;
    public SoundId UseSound => SoundId.DustClean;
    public event Action<HeightChartDustTarget> Used;

    public void OnPointerClick(PointerEventData eventData)
    {
        PuzzleItemUseController controller = GetComponentInParent<PuzzleItemUseController>();
        controller?.TryUseOnTarget(this);
    }

    public bool CanUseItem(ItemDefinition item)
    {
        return item != null && item == acceptedItem && gameObject.activeSelf;
    }

    public bool UseItem(ItemDefinition item)
    {
        if (!CanUseItem(item))
        {
            return false;
        }

        if (hideAfterUse)
        {
            gameObject.SetActive(false);
        }

        Used?.Invoke(this);
        return true;
    }
}
