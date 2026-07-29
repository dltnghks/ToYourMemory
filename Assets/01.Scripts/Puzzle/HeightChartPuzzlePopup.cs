using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class HeightChartPuzzlePopup : PuzzlePopupBase
{
    [Header("Height Chart")]
    [SerializeField] private Image[] dustLayers;

    public int DustLayerCount => dustLayers != null ? dustLayers.Length : 0;

    public bool HasDustRemaining
    {
        get
        {
            if (dustLayers == null)
            {
                return false;
            }

            for (int i = 0; i < dustLayers.Length; i++)
            {
                if (dustLayers[i] != null && dustLayers[i].gameObject.activeSelf)
                {
                    return true;
                }
            }

            return false;
        }
    }

    protected override void Awake()
    {
        base.Awake();
        RebuildReferences();

        HeightChartDustTarget[] targets = GetComponentsInChildren<HeightChartDustTarget>(true);
        for (int i = 0; i < targets.Length; i++)
        {
            targets[i].Used += HandleDustCleaned;
        }
    }

    public bool RemoveDust(int index)
    {
        if (dustLayers == null || index < 0 || index >= dustLayers.Length)
        {
            return false;
        }

        Image dust = dustLayers[index];
        if (dust == null || !dust.gameObject.activeSelf)
        {
            return false;
        }

        dust.gameObject.SetActive(false);
        return true;
    }

    private void RebuildReferences()
    {
        if (dustLayers == null || dustLayers.Length == 0)
        {
            Image[] candidates = GetComponentsInChildren<Image>(true);
            Image[] resolved = new Image[6];
            for (int i = 0; i < candidates.Length; i++)
            {
                Image candidate = candidates[i];
                if (candidate == null || !candidate.name.StartsWith("Dust"))
                {
                    continue;
                }

                if (int.TryParse(candidate.name.Substring(4), out int index) && index > 0 && index <= resolved.Length)
                {
                    resolved[index - 1] = candidate;
                }
            }

            dustLayers = resolved;
        }

        TMP_Text[] textCandidates = GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < textCandidates.Length; i++)
        {
            TMP_Text text = textCandidates[i];
            if (text != null && text.name.StartsWith("Text"))
            {
                text.raycastTarget = false;
            }
        }
    }

    private void HandleDustCleaned(HeightChartDustTarget target)
    {
        if (!HasDustRemaining)
        {
            CompletePuzzle();
        }
    }
}
