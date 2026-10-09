using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class AlbumDetailView : MonoBehaviour
{
    [SerializeField] private GameObject cardLayout;
    [SerializeField] private GameObject photoLayout;
    [SerializeField] private AlbumCardDetailView defaultCardPrefab;
    [SerializeField] private AlbumCardDetailView defaultCardView;
    [SerializeField] private AlbumMemoryIllustrationView photoMemoryView;

    private readonly Dictionary<AlbumCardDetailView, AlbumCardDetailView> cardViews =
        new Dictionary<AlbumCardDetailView, AlbumCardDetailView>();
    private AlbumCardDetailView currentCardView;

    public void ShowCard(AlbumEntryDefinition entry)
    {
        cardLayout.SetActive(true);
        photoLayout.SetActive(false);

        if (defaultCardView != null && defaultCardPrefab != null && !cardViews.ContainsKey(defaultCardPrefab))
        {
            cardViews.Add(defaultCardPrefab, defaultCardView);
            currentCardView = defaultCardView;
        }

        if (currentCardView != null)
        {
            currentCardView.gameObject.SetActive(false);
        }

        if (entry == null || entry.DetailPrefab == null)
        {
            currentCardView = null;
            return;
        }

        if (!cardViews.TryGetValue(entry.DetailPrefab, out AlbumCardDetailView view))
        {
            view = Instantiate(entry.DetailPrefab, cardLayout.transform, false);
            cardViews.Add(entry.DetailPrefab, view);
        }

        currentCardView = view;
        currentCardView.ShowEntry(entry);
        currentCardView.gameObject.SetActive(true);
    }

    public void ShowMemory(AlbumMemoryDefinition memory)
    {
        cardLayout.SetActive(false);
        photoLayout.SetActive(true);

        if (photoMemoryView != null)
        {
            photoMemoryView.ShowMemory(memory);
        }
    }
}
