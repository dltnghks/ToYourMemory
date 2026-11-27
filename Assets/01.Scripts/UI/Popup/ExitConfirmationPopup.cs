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
    private bool returnToTitle;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private PlaytestLogUploader quitUploader;
    private bool waitingForLogUpload;
#endif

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
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (quitUploader != null)
        {
            quitUploader.QuitStateChanged -= HandleQuitUploadState;
        }
#endif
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
        BindButton(cancelButton, CancelExit);
        BindButton(closeButton, CancelExit);
    }

    private void UnbindButtons()
    {
        UnbindButton(confirmButton, ConfirmExit);
        UnbindButton(cancelButton, CancelExit);
        UnbindButton(closeButton, CancelExit);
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
        if (returnToTitle)
        {
            SceneFlowManager sceneFlow = GameServices.SceneFlow;
            if (sceneFlow == null)
            {
                Debug.LogError("ExitConfirmationPopup requires SceneFlowManager to return to the title.");
                return;
            }

            if (!sceneFlow.IsTransitioning)
            {
                Close();
                sceneFlow.LoadTitle();
            }
            return;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (waitingForLogUpload)
        {
            quitUploader?.RetryQuitUpload();
            return;
        }
        if (PlaytestLogRecorder.SupportsCollection(Application.isEditor, Debug.isDebugBuild))
        {
            quitUploader = PlaytestLogRecorder.Uploader;
            if (quitUploader != null && quitUploader.isActiveAndEnabled)
            {
                waitingForLogUpload = true;
                quitUploader.QuitStateChanged += HandleQuitUploadState;
                quitUploader.RequestQuitAfterUpload();
                HandleQuitUploadState(quitUploader.QuitState);
                return;
            }
        }
#endif
        Close();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void ConfigureReturnToTitle(bool enabled)
    {
        returnToTitle = enabled;
    }

    public override bool HandleBack()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (waitingForLogUpload)
        {
            return true;
        }
#endif
        return base.HandleBack();
    }

    private void CancelExit()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (waitingForLogUpload)
        {
            quitUploader?.QuitKeepingLocalLogs();
            return;
        }
#endif
        Close();
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private void HandleQuitUploadState(PlaytestLogUploader.QuitUploadState state)
    {
        bool failed = state == PlaytestLogUploader.QuitUploadState.Failed;
        bool completed = state == PlaytestLogUploader.QuitUploadState.Completed;
        TMPro.TMP_Text[] texts = GetComponentsInChildren<TMPro.TMP_Text>(true);
        foreach (TMPro.TMP_Text text in texts)
        {
            if (text.name == "Title")
            {
                text.text = failed ? "로그 전송 실패" : completed ? "종료 중" : "로그 전송 중";
            }
            else if (text.name == "Message")
            {
                text.text = failed ? "재시도하거나 로그를 로컬에 보관하고\n바로 종료할 수 있습니다." : completed ? "로그 전송이 완료되었습니다." : "남은 로그를 전송한 뒤 종료합니다.";
                text.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 60f);
                text.enableAutoSizing = true;
                text.fontSizeMin = 16f;
                text.fontSizeMax = 22f;
            }
        }

        if (confirmButton != null)
        {
            confirmButton.interactable = failed;
            SetButtonLabel(confirmButton, failed ? "재시도" : "전송 중");
        }
        if (cancelButton != null)
        {
            cancelButton.interactable = failed;
            SetButtonLabel(cancelButton, "바로 종료");
        }
        if (closeButton != null)
        {
            closeButton.interactable = false;
        }
        if (failed && confirmButton != null)
        {
            confirmButton.Select();
        }
    }

    private static void SetButtonLabel(UnityEngine.UI.Button button, string value)
    {
        TMPro.TMP_Text label = button.GetComponentInChildren<TMPro.TMP_Text>(true);
        if (label != null)
        {
            label.text = value;
        }
    }
#endif
}
