using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(ItemAcquiredPopup))]
public sealed class ItemAcquiredPopupVfx : MonoBehaviour
{
    [SerializeField] private UIParticleEffect acquisitionBurst;
    [SerializeField] private UIParticleEffect iconGlow;

    private ItemAcquiredPopup popup;

    public void Configure(UIParticleEffect acquisitionBurst, UIParticleEffect iconGlow)
    {
        ReleaseResources();
        this.acquisitionBurst = acquisitionBurst;
        this.iconGlow = iconGlow;
    }

    public void Play()
    {
        iconGlow?.Play();
        acquisitionBurst?.Play();
    }

    public void Stop()
    {
        acquisitionBurst?.Stop();
        iconGlow?.Stop();
    }

    public void Prepare()
    {
        iconGlow?.Prepare();
        acquisitionBurst?.Prepare();
    }

    public IEnumerator WarmUp()
    {
        if (iconGlow != null)
        {
            yield return iconGlow.WarmUp();
        }

        if (acquisitionBurst != null)
        {
            yield return acquisitionBurst.WarmUp();
        }
    }

    public void ReleaseResources()
    {
        acquisitionBurst?.ReleaseResources();
        iconGlow?.ReleaseResources();
    }

    private void OnEnable()
    {
        popup = popup != null ? popup : GetComponent<ItemAcquiredPopup>();
        popup.VisibilityChanged += HandleVisibilityChanged;
        if (popup.PresentationState == UIPresentationState.Visible)
        {
            Play();
        }
    }

    private void OnDisable()
    {
        if (popup != null)
        {
            popup.VisibilityChanged -= HandleVisibilityChanged;
        }

        Stop();
    }

    private void HandleVisibilityChanged(UIBase view, bool visible)
    {
        if (visible)
        {
            Play();
        }
        else
        {
            Stop();
        }
    }
}
