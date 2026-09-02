using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Image))]
public sealed class PopupBackdrop : MonoBehaviour
{
    [SerializeField] private Image blockerImage;

    private void Awake()
    {
        CacheBlockerImage();
    }

    public void SetVisible(bool visible)
    {
        CacheBlockerImage();
        if (blockerImage != null)
        {
            blockerImage.raycastTarget = visible;
        }

        gameObject.SetActive(visible);
    }

    private void CacheBlockerImage()
    {
        if (blockerImage == null)
        {
            blockerImage = GetComponent<Image>();
        }
    }
}
