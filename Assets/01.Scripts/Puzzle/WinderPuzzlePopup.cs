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

    [Header("Rotation Presentation")]
    [SerializeField] private CanvasGroup rotationGroup;
    [SerializeField] private Image incomingSideImage;
    [SerializeField] private Image rotationBlackout;
    [SerializeField, Min(0.01f)] private float rotateDuration = 0.55f;
    [SerializeField, Range(1.5f, 8f)] private float perspectiveDistance = 2.5f;
    [SerializeField, Min(0f)] private float seamOverlap = 64f;
    [SerializeField, Min(0.01f)] private float blackoutDuration = 0.1f;
    [SerializeField, Min(0f)] private float blackoutHoldDuration = 0.035f;
    [SerializeField, Min(0.01f)] private float revealDuration = 0.18f;

    private RectTransform rotationRoot;
    private Vector2 initialPosition;
    private Vector2 incomingInitialPosition;
    private Coroutine rotationRoutine;
    private WinderRotationFace currentFaceProjection;
    private WinderRotationFace incomingFaceProjection;
    private int currentSide;
    private bool isRotating;
    private bool isHandleConnected;

    public ItemDefinition HandleItem => handleItem;

    public bool CanConnectHandle =>
        !isRotating &&
        !isHandleConnected &&
        currentSide == handleSideIndex &&
        Controller != null &&
        Controller.State == PuzzleState.InProgress;

    protected override void Awake()
    {
        base.Awake();
        RebuildReferences();
        rotationRoot = rotationGroup != null ? rotationGroup.transform as RectTransform : null;
        initialPosition = rotationRoot != null ? rotationRoot.anchoredPosition : Vector2.zero;
        incomingInitialPosition = incomingSideImage != null ? incomingSideImage.rectTransform.anchoredPosition : Vector2.zero;
        currentFaceProjection = orgelImage != null ? orgelImage.GetComponent<WinderRotationFace>() : null;
        incomingFaceProjection = incomingSideImage != null ? incomingSideImage.GetComponent<WinderRotationFace>() : null;
        ResetRotationPresentation();
        SetConnectedHandleVisible(false);
        SetSide(0);
        BindButtons();
    }

    protected override void OnPuzzleInitialized(PuzzleController controller)
    {
        base.OnPuzzleInitialized(controller);
        StopRotation();
        isHandleConnected = controller != null && controller.IsSolved;
        SetConnectedHandleVisible(isHandleConnected);
        SetSide(isHandleConnected ? handleSideIndex : 0);
        SetButtonsInteractable(controller != null && controller.State == PuzzleState.Available);
    }

    protected override void OnShow()
    {
        base.OnShow();
        StopRotation();
        SetButtonsInteractable(Controller != null &&
            (Controller.State == PuzzleState.Available || Controller.State == PuzzleState.InProgress));
    }

    protected override void OnHide()
    {
        StopRotation();
        base.OnHide();
    }

    private void OnDisable()
    {
        StopRotation();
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

        if (orgelImage == null || rotationRoot == null || rotationGroup == null ||
            incomingSideImage == null || rotationBlackout == null ||
            currentFaceProjection == null || incomingFaceProjection == null)
        {
            GameDebugger.LogError("Music box rotation presentation references are missing.", this);
            return;
        }

        rotationRoutine = StartCoroutine(RotateRoutine(direction));
    }

    private IEnumerator RotateRoutine(int direction)
    {
        isRotating = true;
        SetButtonsInteractable(false);
        rotationGroup.blocksRaycasts = false;

        int nextSide = WrapIndex(currentSide + direction, sideSprites.Length);
        incomingSideImage.sprite = sideSprites[nextSide];
        incomingSideImage.preserveAspect = true;
        incomingSideImage.color = orgelImage.color;
        Vector2 currentSize = GetFaceSize(orgelImage);
        Vector2 nextSize = GetFaceSize(incomingSideImage);
        currentFaceProjection.SetRotation(0f, direction, currentSize, nextSize, perspectiveDistance, seamOverlap, false);
        incomingFaceProjection.SetRotation(0f, direction, currentSize, nextSize, perspectiveDistance, seamOverlap, true);
        SetIncomingAlpha(1f);
        incomingSideImage.gameObject.SetActive(true);
        rotationBlackout.gameObject.SetActive(true);

        yield return FadeToBlack();

        if (blackoutHoldDuration > 0f)
        {
            yield return new WaitForSecondsRealtime(blackoutHoldDuration);
        }

        yield return TurnSides(direction, currentSize, nextSize);

        SetSide(nextSide);
        ResetRotationPresentation();
        rotationRoutine = null;
        isRotating = false;
        SetButtonsInteractable(Controller != null && Controller.State == PuzzleState.InProgress);
    }

    private IEnumerator FadeToBlack()
    {
        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, blackoutDuration);
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            SetBlackoutAlpha(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration)));
            yield return null;
        }

        SetBlackoutAlpha(1f);
    }

    private IEnumerator TurnSides(int direction, Vector2 currentSize, Vector2 nextSize)
    {
        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, rotateDuration);
        float fadeDuration = Mathf.Clamp(revealDuration, 0.01f, duration);
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            currentFaceProjection.SetRotation(progress, direction, currentSize, nextSize, perspectiveDistance, seamOverlap, false);
            incomingFaceProjection.SetRotation(progress, direction, currentSize, nextSize, perspectiveDistance, seamOverlap, true);
            SetBlackoutAlpha(1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / fadeDuration)));
            yield return null;
        }
    }

    private Vector2 GetFaceSize(Image image)
    {
        Vector2 size = image.rectTransform.rect.size;
        if (image.sprite == null || !image.preserveAspect)
        {
            return size;
        }

        Vector2 spriteSize = image.sprite.rect.size;
        float scale = Mathf.Min(size.x / Mathf.Max(0.01f, spriteSize.x), size.y / Mathf.Max(0.01f, spriteSize.y));
        return spriteSize * scale;
    }

    private void StopRotation()
    {
        if (rotationRoutine != null)
        {
            StopCoroutine(rotationRoutine);
            rotationRoutine = null;
        }

        isRotating = false;
        ResetRotationPresentation();
    }

    private void ResetRotationPresentation()
    {
        currentFaceProjection?.ResetRotation();
        incomingFaceProjection?.ResetRotation();

        if (rotationRoot != null)
        {
            rotationRoot.anchoredPosition = initialPosition;
        }

        if (rotationGroup != null)
        {
            rotationGroup.alpha = 1f;
            rotationGroup.blocksRaycasts = true;
        }

        if (incomingSideImage != null)
        {
            incomingSideImage.rectTransform.anchoredPosition = incomingInitialPosition;
            SetIncomingAlpha(0f);
            incomingSideImage.gameObject.SetActive(false);
        }

        if (rotationBlackout != null)
        {
            SetBlackoutAlpha(0f);
            rotationBlackout.gameObject.SetActive(false);
        }
    }

    private void SetIncomingAlpha(float alpha)
    {
        Color color = incomingSideImage.color;
        color.a = orgelImage != null ? orgelImage.color.a * alpha : alpha;
        incomingSideImage.color = color;
    }

    private void SetBlackoutAlpha(float alpha)
    {
        rotationBlackout.color = new Color(0f, 0f, 0f, alpha);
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
