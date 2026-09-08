using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public sealed class UIButtonStateVisual : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler,
    IPointerDownHandler,
    IPointerUpHandler
{
    [Header("Target")]
    [SerializeField] private Image image;
    [SerializeField] private RawImage rawImage;

    [Header("Sprites")]
    [SerializeField] private Sprite defaultSprite;
    [SerializeField] private Sprite hoverSprite;
    [SerializeField] private Sprite pressedSprite;
    [SerializeField] private Sprite selectedSprite;
    [SerializeField] private Sprite disabledSprite;

    [Header("Textures")]
    [SerializeField] private Texture defaultTexture;
    [SerializeField] private Texture hoverTexture;
    [SerializeField] private Texture pressedTexture;
    [SerializeField] private Texture selectedTexture;
    [SerializeField] private Texture disabledTexture;

    [Header("Colors")]
    [SerializeField] private Color defaultColor = Color.white;
    [SerializeField] private Color hoverColor = Color.white;
    [SerializeField] private Color pressedColor = Color.white;
    [SerializeField] private Color selectedColor = Color.white;
    [SerializeField] private Color disabledColor = Color.white;

    private Button button;
    private bool isPointerInside;
    private bool isPointerPressed;
    private bool isSelected;

    private void Awake()
    {
        CacheReferences();

        if (button != null)
        {
            button.transition = Selectable.Transition.None;
        }
    }

    private void OnEnable()
    {
        isPointerPressed = false;
        Refresh();
    }

    private void OnDisable()
    {
        isPointerInside = false;
        isPointerPressed = false;
    }

    private void OnCanvasGroupChanged()
    {
        Refresh();
    }

    public void SetSelected(bool selected)
    {
        if (isSelected == selected)
        {
            return;
        }

        isSelected = selected;
        Refresh();
    }

    public void Refresh()
    {
        CacheReferences();

        VisualState state = GetVisualState();
        ApplySprite(state);
        ApplyTexture(state);
        ApplyColor(state);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!IsInteractable())
        {
            return;
        }

        isPointerInside = true;
        Refresh();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isPointerInside = false;
        Refresh();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!IsInteractable())
        {
            return;
        }

        isPointerPressed = true;
        Refresh();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        isPointerPressed = false;
        Refresh();
    }

    private void CacheReferences()
    {
        if (button == null)
        {
            button = GetComponent<Button>();
        }

        if (image == null && rawImage == null)
        {
            image = GetComponent<Image>();
            rawImage = image == null ? GetComponent<RawImage>() : null;
        }
    }

    private bool IsInteractable()
    {
        return button == null || button.IsInteractable();
    }

    private VisualState GetVisualState()
    {
        if (!IsInteractable())
        {
            return VisualState.Disabled;
        }

        if (isPointerPressed)
        {
            return VisualState.Pressed;
        }

        if (isSelected)
        {
            return VisualState.Selected;
        }

        return isPointerInside ? VisualState.Hover : VisualState.Default;
    }

    private void ApplySprite(VisualState state)
    {
        if (image == null)
        {
            return;
        }

        Sprite sprite = GetSprite(state);
        if (sprite != null)
        {
            image.sprite = sprite;
        }
    }

    private void ApplyTexture(VisualState state)
    {
        if (rawImage == null)
        {
            return;
        }

        Texture texture = GetTexture(state);
        if (texture != null)
        {
            rawImage.texture = texture;
        }
    }

    private void ApplyColor(VisualState state)
    {
        Color color = GetColor(state);

        if (image != null)
        {
            image.color = color;
        }

        if (rawImage != null)
        {
            rawImage.color = color;
        }
    }

    private Sprite GetSprite(VisualState state)
    {
        switch (state)
        {
            case VisualState.Hover:
                return hoverSprite != null ? hoverSprite : defaultSprite;
            case VisualState.Pressed:
                return pressedSprite != null ? pressedSprite : defaultSprite;
            case VisualState.Selected:
                return selectedSprite != null ? selectedSprite : defaultSprite;
            case VisualState.Disabled:
                return disabledSprite != null ? disabledSprite : defaultSprite;
            default:
                return defaultSprite;
        }
    }

    private Texture GetTexture(VisualState state)
    {
        switch (state)
        {
            case VisualState.Hover:
                return hoverTexture != null ? hoverTexture : defaultTexture;
            case VisualState.Pressed:
                return pressedTexture != null ? pressedTexture : defaultTexture;
            case VisualState.Selected:
                return selectedTexture != null ? selectedTexture : defaultTexture;
            case VisualState.Disabled:
                return disabledTexture != null ? disabledTexture : defaultTexture;
            default:
                return defaultTexture;
        }
    }

    private Color GetColor(VisualState state)
    {
        switch (state)
        {
            case VisualState.Hover:
                return hoverColor;
            case VisualState.Pressed:
                return pressedColor;
            case VisualState.Selected:
                return selectedColor;
            case VisualState.Disabled:
                return disabledColor;
            default:
                return defaultColor;
        }
    }

    private enum VisualState
    {
        Default,
        Hover,
        Pressed,
        Selected,
        Disabled,
    }
}
