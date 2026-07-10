using UnityEngine;

[DisallowMultipleComponent]
public sealed class PopupPuzzleRunner : MonoBehaviour, IPuzzleRunner
{
    [SerializeField] private PuzzlePopupBase popupPrefabOverride;

    private PuzzlePopupBase activePopup;
    private PuzzleContext activeContext;

    public bool CanOpen(PuzzleContext context)
    {
        UIManager uiManager = GameServices.UI;
        return context != null && context.Controller != null && uiManager != null && uiManager.PopupRoot != null;
    }

    public bool Open(PuzzleContext context)
    {
        if (!CanOpen(context))
        {
            Debug.LogError("UIManager or popup root is missing.", this);
            return false;
        }

        UIManager uiManager = GameServices.UI;
        activeContext = context;
        activePopup = EnsurePopup(uiManager.PopupRoot, context);
        activePopup.Hidden -= HandlePopupHidden;
        activePopup.Hidden += HandlePopupHidden;
        activePopup.InitializePuzzle(context.Controller);
        uiManager.OpenPopup(activePopup);
        return true;
    }

    public void Close(PuzzleContext context)
    {
        if (activePopup != null)
        {
            activePopup.Close();
            return;
        }

        PuzzleContext closeContext = context ?? activeContext;
        closeContext?.Controller.NotifyRunnerClosed(this);
    }

    private void HandlePopupHidden(PuzzlePopupBase popup)
    {
        if (activePopup != popup)
        {
            return;
        }

        activePopup.Hidden -= HandlePopupHidden;
        activePopup = null;

        PuzzleContext closedContext = activeContext;
        activeContext = null;
        closedContext?.Controller.NotifyRunnerClosed(this);
    }

    private PuzzlePopupBase EnsurePopup(RectTransform parent, PuzzleContext context)
    {
        if (activePopup != null)
        {
            return activePopup;
        }

        PuzzlePopupBase prefab = ResolvePopupPrefab(context);
        if (prefab == null)
        {
            return SimplePuzzlePopup.Create(parent);
        }

        PuzzlePopupBase popup = Instantiate(prefab, parent);
        popup.name = prefab.name;
        return popup;
    }

    private PuzzlePopupBase ResolvePopupPrefab(PuzzleContext context)
    {
        if (popupPrefabOverride != null)
        {
            return popupPrefabOverride;
        }

        if (context != null && context.Controller != null && context.Controller.PopupPrefabOverride != null)
        {
            return context.Controller.PopupPrefabOverride;
        }

        return context != null && context.Definition != null ? context.Definition.PopupPrefab : null;
    }
}
