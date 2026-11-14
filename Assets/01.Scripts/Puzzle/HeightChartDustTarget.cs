using System;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class HeightChartDustTarget : MonoBehaviour, IPuzzleItemUseTarget, IPuzzleItemUseSoundTarget
{
    [SerializeField] private string progressId;
    [SerializeField] private ItemDefinition acceptedItem;
    [SerializeField] private bool consumeItem = true;
    [SerializeField] private bool hideAfterUse = true;
    [SerializeField, Min(1f)] private float horizontalDistanceToClean = 240f;

    private Image dustImage;
    private float originalAlpha;
    private float cleanedFraction;
    private bool hasOriginalAlpha;
    private bool isCleaned;

    public bool ConsumeItem => consumeItem;
    public string ProgressId => progressId;
    public SoundId UseSound => SoundId.DustClean;
    public float CleanedFraction => cleanedFraction;
    public event Action<HeightChartDustTarget> Used;

    private void Awake()
    {
        CacheImage();
    }

    public bool CanUseItem(ItemDefinition item)
    {
        return item != null && item == acceptedItem && gameObject.activeSelf && !isCleaned;
    }

    public bool UseItem(ItemDefinition item)
    {
        if (!CanUseItem(item))
        {
            return false;
        }

        CompleteCleaning();
        return true;
    }

    internal bool Brush(ItemDefinition item, float horizontalDistance)
    {
        if (!CanUseItem(item) || horizontalDistance <= 0f || float.IsNaN(horizontalDistance) || float.IsInfinity(horizontalDistance))
        {
            return false;
        }

        CacheImage();
        float next = Mathf.Clamp01(cleanedFraction + horizontalDistance / Mathf.Max(1f, horizontalDistanceToClean));
        if (next >= 1f)
        {
            if (consumeItem && (GameServices.Inventory == null || !GameServices.Inventory.UseItem(item)))
            {
                return false;
            }

            return UseItem(item);
        }

        cleanedFraction = next;
        ApplyAlpha();
        return true;
    }

    public void RestoreCleaning(bool completed)
    {
        CacheImage();
        isCleaned = completed;
        cleanedFraction = completed ? 1f : 0f;
        ApplyAlpha();
        gameObject.SetActive(!completed);
    }

    internal void CompleteCleaning()
    {
        if (isCleaned)
        {
            return;
        }

        CacheImage();
        isCleaned = true;
        cleanedFraction = 1f;
        ApplyAlpha();
        if (hideAfterUse)
        {
            gameObject.SetActive(false);
        }

        Used?.Invoke(this);
    }

    private void CacheImage()
    {
        if (dustImage == null)
        {
            dustImage = GetComponent<Image>();
        }

        if (!hasOriginalAlpha && dustImage != null)
        {
            originalAlpha = dustImage.color.a;
            hasOriginalAlpha = true;
        }
    }

    private void ApplyAlpha()
    {
        if (dustImage == null || !hasOriginalAlpha)
        {
            return;
        }

        Color color = dustImage.color;
        color.a = originalAlpha * (1f - cleanedFraction);
        dustImage.color = color;
    }
}
