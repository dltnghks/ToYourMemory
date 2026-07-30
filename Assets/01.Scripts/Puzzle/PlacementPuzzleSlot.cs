using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class PlacementPuzzleSlot : MonoBehaviour, IDropHandler, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private string acceptedPlacementId;
    [SerializeField] private string acceptedGroupId;
    [SerializeField] private RectTransform snapTarget;
    [SerializeField] private Image feedbackImage;
    [SerializeField] private bool useFeedbackImage = true;
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color hoverColor = new Color(0.45f, 0.85f, 1f, 1f);
    [SerializeField] private Color occupiedColor = new Color(0.45f, 1f, 0.55f, 1f);

    private PlacementPuzzlePiece currentPiece;
    private PlacementPuzzlePopup popup;

    public string AcceptedPlacementId => acceptedPlacementId;
    public string AcceptedGroupId => acceptedGroupId;
    public RectTransform SnapTarget => snapTarget != null ? snapTarget : transform as RectTransform;
    public PlacementPuzzlePiece CurrentPiece => currentPiece;

    private void Awake()
    {
        popup = GetComponentInParent<PlacementPuzzlePopup>();
        snapTarget = snapTarget != null ? snapTarget : transform as RectTransform;
        if (useFeedbackImage)
        {
            feedbackImage = feedbackImage != null ? feedbackImage : GetComponent<Image>();
        }
        else
        {
            feedbackImage = null;
        }
        SetFeedback(false, false);
    }

    public void OnDrop(PointerEventData eventData)
    {
        popup = popup != null ? popup : GetComponentInParent<PlacementPuzzlePopup>();
        PlacementPuzzlePiece piece = eventData != null && eventData.pointerDrag != null
            ? eventData.pointerDrag.GetComponentInParent<PlacementPuzzlePiece>()
            : null;
        popup?.HandleDrop(this, piece);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        popup?.SetSlotHover(this, true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        popup?.SetSlotHover(this, false);
    }

    internal void SetCurrentPiece(PlacementPuzzlePiece piece)
    {
        currentPiece = piece;
        SetFeedback(false, piece != null);
    }

    internal void SetFeedback(bool hovered, bool occupied)
    {
        if (feedbackImage != null)
        {
            feedbackImage.color = occupied ? occupiedColor : hovered ? hoverColor : normalColor;
        }
    }

    internal void SetRaycastTarget(bool enabled)
    {
        if (feedbackImage != null)
        {
            feedbackImage.raycastTarget = enabled;
        }
    }
}
