using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class WinderPuzzlePopup : PuzzlePopupBase
{
    [Header("Winder Orgel")]
    [SerializeField] private Button leftButton;
    [SerializeField] private Button rightButton;
    [SerializeField] private Image orgelImage;
    [SerializeField] private Image connectedHandleImage;
    [SerializeField] private ItemDefinition handleItem;
    [SerializeField] private int handleSideIndex = 1;
    [SerializeField] private Sprite[] sideSprites = new Sprite[4];
    [SerializeField] private float rotateDuration = 0.2f;
    [SerializeField, Range(0.01f, 0.5f)] private float minimumWidth = 0.05f;

    private Vector3 initialScale;
    private int currentSide;
    private bool isRotating;
    private bool isHandleConnected;

    public bool CanConnectHandle =>
        !isHandleConnected &&
        currentSide == handleSideIndex &&
        Controller != null &&
        Controller.State == PuzzleState.InProgress;

    protected override void Awake()
    {
        base.Awake();
        RebuildReferences();
        initialScale = orgelImage != null ? orgelImage.rectTransform.localScale : Vector3.one;
        SetConnectedHandleVisible(false);
        SetSide(0);
        BindButtons();
    }

    protected override void OnPuzzleInitialized(PuzzleController controller)
    {
        base.OnPuzzleInitialized(controller);
        if (controller != null && controller.State == PuzzleState.Completed)
        {
            isHandleConnected = true;
            SetConnectedHandleVisible(true);
        }
        GameDebugger.Log(controller.State.ToString());
        SetButtonsInteractable(controller != null && controller.State == PuzzleState.Available);
    }

    protected override void OnShow()
    {
        base.OnShow();
        SetButtonsInteractable(Controller != null && Controller.State == PuzzleState.Available);
    }

    private void OnDestroy()
    {
        if (leftButton != null)
        {
            leftButton.onClick.RemoveListener(RotateLeft);
        }

        if (rightButton != null)
        {
            rightButton.onClick.RemoveListener(RotateRight);
        }
    }

    private void RotateLeft()
    {
        Rotate(-1);
    }

    private void RotateRight()
    {
        Rotate(1);
    }

    private void Rotate(int direction)
    {
        if (isRotating || sideSprites == null || sideSprites.Length == 0 ||
            Controller == null || Controller.State != PuzzleState.InProgress)
        {
            return;
        }

        StartCoroutine(RotateRoutine(direction));
    }

    private IEnumerator RotateRoutine(int direction)
    {
        isRotating = true;
        SetButtonsInteractable(false);

        yield return ScaleWidth(1f, minimumWidth, rotateDuration * 0.5f);

        currentSide = WrapIndex(currentSide + direction, sideSprites.Length);
        SetSide(currentSide);

        yield return ScaleWidth(minimumWidth, 1f, rotateDuration * 0.5f);

        isRotating = false;
        SetButtonsInteractable(Controller != null && Controller.State == PuzzleState.InProgress);
    }

    private IEnumerator ScaleWidth(float from, float to, float duration)
    {
        if (orgelImage == null)
        {
            yield break;
        }

        float elapsed = 0f;
        float safeDuration = Mathf.Max(0.01f, duration);
        while (elapsed < safeDuration)
        {
            elapsed += Time.deltaTime;
            float normalizedTime = Mathf.Clamp01(elapsed / safeDuration);
            float width = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, normalizedTime));
            orgelImage.rectTransform.localScale = new Vector3(
                initialScale.x * width,
                initialScale.y,
                initialScale.z);
            yield return null;
        }

        orgelImage.rectTransform.localScale = new Vector3(initialScale.x * to, initialScale.y, initialScale.z);
    }

    private void SetSide(int side)
    {
        if (orgelImage == null || sideSprites == null || sideSprites.Length == 0)
        {
            return;
        }

        currentSide = WrapIndex(side, sideSprites.Length);
        orgelImage.sprite = sideSprites[currentSide];
        orgelImage.preserveAspect = true;
    }

    public bool TryConnectHandle(ItemDefinition item)
    {
        if (item == null || item != handleItem || !CanConnectHandle)
        {
            return false;
        }

        isHandleConnected = true;
        SetConnectedHandleVisible(true);
        SetButtonsInteractable(false);
        GameServices.Audio?.Play(SoundId.ItemPlaced);
        CompletePuzzle();
        return true;
    }

    private void SetConnectedHandleVisible(bool visible)
    {
        if (connectedHandleImage != null)
        {
            connectedHandleImage.gameObject.SetActive(visible);
            connectedHandleImage.raycastTarget = false;
        }
    }

    private void SetButtonsInteractable(bool interactable)
    {
        GameDebugger.Log(interactable.ToString());
        if (isRotating)
        {
            interactable = false;
        }

        if (leftButton != null)
        {
            leftButton.interactable = interactable;
        }

        if (rightButton != null)
        {
            rightButton.interactable = interactable;
        }
    }

    private void RebuildReferences()
    {
        leftButton = leftButton != null ? leftButton : FindChild<Button>("LeftButton");
        rightButton = rightButton != null ? rightButton : FindChild<Button>("RightButton");
        orgelImage = orgelImage != null ? orgelImage : FindChild<Image>("OrgelImage");
        connectedHandleImage = connectedHandleImage != null ? connectedHandleImage : FindChild<Image>("ConnectedHandleImage");
    }

    private void BindButtons()
    {
        if (leftButton != null)
        {
            leftButton.onClick.RemoveListener(RotateLeft);
            leftButton.onClick.AddListener(RotateLeft);
        }

        if (rightButton != null)
        {
            rightButton.onClick.RemoveListener(RotateRight);
            rightButton.onClick.AddListener(RotateRight);
        }
    }

    private T FindChild<T>(string childName) where T : Component
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];
            if (child.name == childName && child.TryGetComponent(out T component))
            {
                return component;
            }
        }

        return null;
    }

    private int WrapIndex(int value, int length)
    {
        int wrapped = value % length;
        return wrapped < 0 ? wrapped + length : wrapped;
    }
}
