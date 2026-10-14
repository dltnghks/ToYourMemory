using System;
using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public sealed class MirrorStainTarget : MonoBehaviour, IPointerClickHandler, IPuzzleItemUseTarget, IPuzzleItemUseSoundTarget
{
    [SerializeField] private string progressId;
    [SerializeField] private ItemDefinition acceptedItem;
    [SerializeField] private bool consumeItem;
    [SerializeField] private bool hideAfterUse = true;

    public bool ConsumeItem => consumeItem;
    public string ProgressId => progressId;
    public SoundId UseSound => SoundId.GlassClean;
    public event Action<MirrorStainTarget> Cleaned;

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

        Cleaned?.Invoke(this);
        return true;
    }
}
