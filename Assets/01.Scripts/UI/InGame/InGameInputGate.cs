using System;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class InGameInputGate : MonoBehaviour
{
    [Serializable]
    private struct ShortcutBinding
    {
        public Key key;
        public InGameMenuSection section;

        public ShortcutBinding(Key key, InGameMenuSection section)
        {
            this.key = key;
            this.section = section;
        }
    }

    [SerializeField] private ShortcutBinding[] shortcuts =
    {
        new ShortcutBinding(Key.R, InGameMenuSection.Inventory)
    };

    private InGameMenuPresenter presenter;

    public bool CanUseMenuShortcuts
    {
        get
        {
            presenter = presenter != null ? presenter : GetComponent<InGameMenuPresenter>();
            GameManager game = GameServices.Manager;
            if (!isActiveAndEnabled || presenter == null || !presenter.IsMenuInputAvailable || game == null ||
                (game.CurrentState != GameState.Playing && game.CurrentState != GameState.Paused) ||
                (GameServices.Dialogue != null && GameServices.Dialogue.IsPlaying) ||
                (GameServices.SceneFlow != null && GameServices.SceneFlow.IsTransitioning))
            {
                return false;
            }

            UIPopupBase topPopup = presenter.Manager != null ? presenter.Manager.TopPopup : null;
            if (topPopup == null)
            {
                return game.CurrentState == GameState.Playing;
            }

            return topPopup.IsOpen && !topPopup.IsTransitioning && presenter.IsManagedMenuPopup(topPopup);
        }
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !CanUseMenuShortcuts)
        {
            return;
        }

        for (int i = 0; i < shortcuts.Length; i++)
        {
            Key key = shortcuts[i].key;
            if (key != Key.None && keyboard[key].wasPressedThisFrame)
            {
                TryHandleKey(key);
                return;
            }
        }
    }

    public bool TryHandleKey(Key key)
    {
        if (key == Key.None || !CanUseMenuShortcuts)
        {
            return false;
        }

        for (int i = 0; i < shortcuts.Length; i++)
        {
            if (shortcuts[i].key == key)
            {
                return presenter.TryToggleMenuSection(shortcuts[i].section);
            }
        }

        return false;
    }
}
