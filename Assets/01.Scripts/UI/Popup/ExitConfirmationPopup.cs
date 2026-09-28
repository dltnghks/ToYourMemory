using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class ExitConfirmationPopup : UIPopupBase
{
    private Button confirmButton;
    private Button cancelButton;
    private Button closeButton;
    private Coroutine selectDefaultButtonRoutine;

    protected override void Awake()
    {
        base.Awake();
        BindButtons();
    }

    protected override void OnShow()
    {
        base.OnShow();
        BindButtons();

        if (selectDefaultButtonRoutine != null)
        {
            StopCoroutine(selectDefaultButtonRoutine);
        }

        selectDefaultButtonRoutine = StartCoroutine(SelectDefaultButton());
    }

    protected override void OnHide()
    {
        base.OnHide();

        if (selectDefaultButtonRoutine != null)
        {
            StopCoroutine(selectDefaultButtonRoutine);
            selectDefaultButtonRoutine = null;
        }
    }

    private void OnDestroy()
    {
        if (selectDefaultButtonRoutine != null)
        {
            StopCoroutine(selectDefaultButtonRoutine);
        }

        UnbindButtons();
    }

    private IEnumerator SelectDefaultButton()
    {
        yield return null;

        if (cancelButton != null && cancelButton.IsActive() && cancelButton.IsInteractable())
        {
            cancelButton.Select();
        }

        selectDefaultButtonRoutine = null;
    }

    private void BindButtons()
    {
        confirmButton = confirmButton != null ? confirmButton : FindButton("ConfirmButton");
        cancelButton = cancelButton != null ? cancelButton : FindButton("CancelButton");
        closeButton = closeButton != null ? closeButton : FindButton("CloseButton");

        BindButton(confirmButton, ConfirmExit);
        BindButton(cancelButton, Close);
        BindButton(closeButton, Close);
    }

    private void UnbindButtons()
    {
        UnbindButton(confirmButton, ConfirmExit);
        UnbindButton(cancelButton, Close);
        UnbindButton(closeButton, Close);
    }

    private static void BindButton(Button button, UnityEngine.Events.UnityAction listener)
    {
        if (button == null)
        {
            return;
        }

        button.onClick.RemoveListener(listener);
        button.onClick.AddListener(listener);
    }

    private static void UnbindButton(Button button, UnityEngine.Events.UnityAction listener)
    {
        if (button != null)
        {
            button.onClick.RemoveListener(listener);
        }
    }

    private Button FindButton(string objectName)
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];
            if (child.name == objectName && child.TryGetComponent(out Button button))
            {
                return button;
            }
        }

        return null;
    }

    private void ConfirmExit()
    {
        Close();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}