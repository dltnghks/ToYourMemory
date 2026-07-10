using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class InteractionMessageView : MonoBehaviour
{
    [SerializeField] private CanvasGroup messageGroup;
    [SerializeField] private Image background;
    [SerializeField] private TMP_Text messageText;

    public void Configure(Color backgroundColor, Color textColor)
    {
        ResolveReferences();

        if (background != null)
        {
            background.color = backgroundColor;
            background.raycastTarget = false;
        }

        if (messageText != null)
        {
            messageText.color = textColor;
            messageText.raycastTarget = false;
        }
    }

    public void Show(string message)
    {
        ResolveReferences();
        if (messageGroup == null || messageText == null)
        {
            return;
        }

        messageText.text = message;
        messageGroup.alpha = 1f;
        messageGroup.blocksRaycasts = false;
        messageGroup.interactable = false;
        messageGroup.gameObject.SetActive(true);
        messageGroup.transform.SetAsLastSibling();
    }

    public void Hide()
    {
        ResolveReferences();
        if (messageGroup == null)
        {
            return;
        }

        messageGroup.alpha = 0f;
        messageGroup.gameObject.SetActive(false);
    }

    private void ResolveReferences()
    {
        if (messageGroup == null)
        {
            messageGroup = GetComponent<CanvasGroup>();
        }

        if (background == null)
        {
            background = GetComponent<Image>();
        }

        if (messageText == null)
        {
            messageText = GetComponentInChildren<TMP_Text>(true);
        }
    }
}
