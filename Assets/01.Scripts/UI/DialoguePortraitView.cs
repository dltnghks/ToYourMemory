using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(UnityEngine.UI.Image))]
public sealed class DialoguePortraitView : MonoBehaviour
{
    [SerializeField] private UnityEngine.UI.Image portraitImage;

    public void ShowPortrait(Sprite portrait)
    {
        if (portraitImage == null)
        {
            portraitImage = GetComponent<UnityEngine.UI.Image>();
        }

        portraitImage.sprite = portrait;
        portraitImage.preserveAspect = true;
        portraitImage.raycastTarget = false;
        portraitImage.enabled = portrait != null;
    }
}
