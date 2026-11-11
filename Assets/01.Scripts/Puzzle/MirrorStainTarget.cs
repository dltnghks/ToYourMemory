using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Image))]
public sealed class MirrorStainTarget : MonoBehaviour, IPointerExitHandler, ICanvasRaycastFilter,
    IPuzzleItemUseTarget, IPuzzleItemUseSoundTarget
{
    [SerializeField] private string progressId;
    [SerializeField] private ItemDefinition acceptedItem;
    [SerializeField] private bool consumeItem;
    [SerializeField] private bool hideAfterUse = true;
    [SerializeField, Min(1f)] private float brushRadius = 24f;
    [SerializeField, Range(0.5f, 1f)] private float completionThreshold = 0.9f;

    private Image stainImage;
    private Sprite originalSprite;
    private Sprite runtimeSprite;
    private Texture2D runtimeTexture;
    private MirrorWipeMask wipeMask;
    private Color32[] originalPixels;
    private PuzzleItemUseController itemUse;
    private MirrorCleaningPuzzlePopup popup;
    private ItemDefinition strokeItem;
    private IDisposable cleaningSound;
    private Vector2 previousPoint;
    private bool hasPreviousPoint;
    private bool isWiping;
    private bool isCleaned;
    private int pointerId;
    private float lastErasedTime;

    public bool ConsumeItem => consumeItem;
    public string ProgressId => progressId;
    public SoundId UseSound => SoundId.GlassClean;
    public float CleanedFraction => isCleaned ? 1f : wipeMask != null ? wipeMask.CleanedFraction : 0f;
    public event Action<MirrorStainTarget> Cleaned;

    private void Awake()
    {
        BindReferences();
    }

    private void OnEnable()
    {
        BindReferences();
        if (itemUse != null)
        {
            itemUse.SelectedItemChanged -= HandleSelectedItemChanged;
            itemUse.SelectedItemChanged += HandleSelectedItemChanged;
        }
    }

    private void Update()
    {
        if (cleaningSound != null && Time.unscaledTime - lastErasedTime > 0.12f)
        {
            StopCleaningSound();
        }
    }

    private void OnDisable()
    {
        StopWiping();
        if (itemUse != null)
        {
            itemUse.SelectedItemChanged -= HandleSelectedItemChanged;
        }
    }

    private void OnDestroy()
    {
        StopWiping();
        ReleaseSurface();
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
        {
            StopWiping();
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        BindReferences();
        popup?.BeginWipeInput(eventData, this);
    }

    public void OnDrag(PointerEventData eventData)
    {
        popup?.DragWipeInput(eventData, this);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        popup?.EndWipeInput(eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        popup?.EndWipeInput(eventData);
    }

    internal bool BeginWiping(PointerEventData eventData)
    {
        BindReferences();
        if (!IsLeftPointer(eventData) || !CanWipe() || !EnsureSurface())
        {
            return false;
        }

        StopWiping();
        pointerId = eventData.pointerId;
        strokeItem = itemUse.SelectedItem;
        isWiping = true;
        Wipe(eventData);
        return true;
    }

    internal void ContinueWiping(PointerEventData eventData)
    {
        if (IsLeftPointer(eventData) && isWiping && pointerId == eventData.pointerId)
        {
            if (!CanWipe() || itemUse.SelectedItem != strokeItem)
            {
                StopWiping();
                return;
            }

            Wipe(eventData);
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hasPreviousPoint = false;
        StopCleaningSound();
    }

    public bool IsRaycastLocationValid(Vector2 screenPosition, Camera eventCamera)
    {
        BindReferences();
        if (isCleaned || (originalPixels == null && !EnsureSurface()) ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                stainImage.rectTransform, screenPosition, eventCamera, out Vector2 localPoint))
        {
            return false;
        }

        Rect rect = GetDrawingRect();
        if (rect.width <= 0f || rect.height <= 0f || !rect.Contains(localPoint))
        {
            return false;
        }

        int x = Mathf.Clamp((int)((localPoint.x - rect.xMin) / rect.width * runtimeTexture.width), 0, runtimeTexture.width - 1);
        int y = Mathf.Clamp((int)((localPoint.y - rect.yMin) / rect.height * runtimeTexture.height), 0, runtimeTexture.height - 1);
        return originalPixels[y * runtimeTexture.width + x].a > 12;
    }

    public void StopWiping()
    {
        isWiping = false;
        hasPreviousPoint = false;
        strokeItem = null;
        StopCleaningSound();
    }

    public void RestoreCleaning(bool completed)
    {
        StopWiping();
        ReleaseSurface();
        isCleaned = completed;
        gameObject.SetActive(!completed);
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

        isCleaned = true;
        StopWiping();

        if (hideAfterUse)
        {
            gameObject.SetActive(false);
        }

        Cleaned?.Invoke(this);
        return true;
    }

    private bool CanWipe()
    {
        return isActiveAndEnabled && popup != null && popup.CanClean && itemUse != null &&
            !itemUse.IsUseAnimationPlaying && CanUseItem(itemUse.SelectedItem) &&
            GameServices.Inventory != null && GameServices.Inventory.HasItem(itemUse.SelectedItem);
    }

    private void Wipe(PointerEventData eventData)
    {
        GameObject hit = eventData.pointerCurrentRaycast.gameObject;
        MirrorStainTarget hitStain = hit != null ? hit.GetComponentInParent<MirrorStainTarget>() : null;
        if ((hit != null && hitStain != this &&
                (hitStain != null || hit.GetComponentInParent<MirrorCleaningPuzzlePopup>() != popup ||
                 hit.GetComponentInParent<Selectable>() != null || hit.GetComponentInParent<PuzzleInventoryIndexItem>() != null)) ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                stainImage.rectTransform, eventData.position, eventData.pressEventCamera, out Vector2 localPoint))
        {
            hasPreviousPoint = false;
            StopCleaningSound();
            return;
        }

        Rect drawingRect = GetDrawingRect();
        if (drawingRect.width <= 0f || drawingRect.height <= 0f || !drawingRect.Contains(localPoint))
        {
            hasPreviousPoint = false;
            StopCleaningSound();
            return;
        }

        Vector2 point = new Vector2((localPoint.x - drawingRect.xMin) / drawingRect.width,
            (localPoint.y - drawingRect.yMin) / drawingRect.height);
        Vector2 radius = new Vector2(brushRadius / drawingRect.width, brushRadius / drawingRect.height);
        bool changed = wipeMask.EraseStroke(hasPreviousPoint ? previousPoint : point, point, radius);
        previousPoint = point;
        hasPreviousPoint = true;
        if (!changed)
        {
            StopCleaningSound();
            return;
        }

        wipeMask.ApplyTo(runtimeTexture);
        lastErasedTime = Time.unscaledTime;
        if (cleaningSound == null)
        {
            cleaningSound = GameServices.Audio?.PlayLoop(UseSound);
        }

        if (wipeMask.CleanedFraction >= completionThreshold)
        {
            ItemDefinition item = strokeItem;
            if (!consumeItem || GameServices.Inventory.UseItem(item))
            {
                UseItem(item);
            }
            else
            {
                StopWiping();
            }
        }
    }

    private Rect GetDrawingRect()
    {
        Rect rect = stainImage.GetPixelAdjustedRect();
        if (stainImage.preserveAspect && originalSprite != null && rect.width > 0f && rect.height > 0f)
        {
            float ratio = originalSprite.rect.width / originalSprite.rect.height;
            if (ratio > rect.width / rect.height)
            {
                float height = rect.width / ratio;
                rect.y += (rect.height - height) * stainImage.rectTransform.pivot.y;
                rect.height = height;
            }
            else
            {
                float width = rect.height * ratio;
                rect.x += (rect.width - width) * stainImage.rectTransform.pivot.x;
                rect.width = width;
            }
        }
        return rect;
    }

    private bool EnsureSurface()
    {
        if (wipeMask != null)
        {
            return true;
        }

        originalSprite = stainImage.sprite;
        if (originalSprite == null)
        {
            return false;
        }

        Rect rect = originalSprite.textureRect;
        int width = Mathf.RoundToInt(rect.width);
        int height = Mathf.RoundToInt(rect.height);
        Texture2D source = originalSprite.texture;
        RenderTexture temporary = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture previous = RenderTexture.active;
        bool previousSrgbWrite = GL.sRGBWrite;
        try
        {
            GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
            Graphics.Blit(source, temporary, new Vector2(rect.width / source.width, rect.height / source.height),
                new Vector2(rect.x / source.width, rect.y / source.height));
            RenderTexture.active = temporary;
            runtimeTexture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name + " Wipe Surface",
                hideFlags = HideFlags.DontSave,
                filterMode = source.filterMode,
                wrapMode = TextureWrapMode.Clamp
            };
            runtimeTexture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0, false);
            runtimeTexture.Apply(false, false);
        }
        finally
        {
            RenderTexture.active = previous;
            GL.sRGBWrite = previousSrgbWrite;
            RenderTexture.ReleaseTemporary(temporary);
        }

        originalPixels = runtimeTexture.GetPixels32();
        wipeMask = new MirrorWipeMask(width, height, originalPixels);
        Vector2 pivot = originalSprite.pivot / originalSprite.rect.size;
        runtimeSprite = Sprite.Create(runtimeTexture, new Rect(0f, 0f, width, height), pivot,
            originalSprite.pixelsPerUnit, 0, SpriteMeshType.FullRect, originalSprite.border);
        runtimeSprite.name = name + " Wiped Sprite";
        runtimeSprite.hideFlags = HideFlags.DontSave;
        stainImage.sprite = runtimeSprite;
        return true;
    }

    private void ReleaseSurface()
    {
        if (stainImage != null && runtimeSprite != null && stainImage.sprite == runtimeSprite)
        {
            stainImage.sprite = originalSprite;
        }
        DestroyRuntimeObject(runtimeSprite);
        DestroyRuntimeObject(runtimeTexture);
        runtimeSprite = null;
        runtimeTexture = null;
        wipeMask = null;
        originalPixels = null;
    }

    private static void DestroyRuntimeObject(UnityEngine.Object target)
    {
        if (target == null) { return; }
        if (Application.isPlaying) { Destroy(target); }
        else { DestroyImmediate(target); }
    }

    private void BindReferences()
    {
        stainImage = stainImage != null ? stainImage : GetComponent<Image>();
        itemUse = itemUse != null ? itemUse : GetComponentInParent<PuzzleItemUseController>();
        popup = popup != null ? popup : GetComponentInParent<MirrorCleaningPuzzlePopup>();
    }

    private void HandleSelectedItemChanged(ItemDefinition item)
    {
        if (item != strokeItem)
        {
            StopWiping();
        }
    }

    private void StopCleaningSound()
    {
        cleaningSound?.Dispose();
        cleaningSound = null;
    }

    private static bool IsLeftPointer(PointerEventData eventData)
    {
        return eventData != null && eventData.button == PointerEventData.InputButton.Left;
    }
}
