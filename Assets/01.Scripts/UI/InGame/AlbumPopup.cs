using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class AlbumPopup : UIPopupBase
{
    [Header("Entries (null entries keep an empty slot)")]
    [SerializeField] private AlbumEntryDefinition[] cardEntries = new AlbumEntryDefinition[8];
    [SerializeField] private AlbumEntryDefinition[] photoEntries = new AlbumEntryDefinition[0];

    [Header("Views")]
    [SerializeField] private GameObject listRoot;
    [SerializeField] private AlbumSlotView[] slots;
    [SerializeField] private AlbumDetailView detailView;

    [Header("Navigation")]
    [SerializeField] private Button closeButton;
    [SerializeField] private Button returnButton;
    [SerializeField] private Button previousButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private Button cardsButton;
    [SerializeField] private Button photosButton;
    [SerializeField] private UIButtonStateVisual cardsVisual;
    [SerializeField] private UIButtonStateVisual photosVisual;
    [SerializeField] private Transform tabBackLayer;
    [SerializeField] private Transform tabFrontLayer;
    [SerializeField] private float selectedTabOffset = -18f;

    private AlbumCollection collection;
    private AlbumEntryDefinition selectedEntry;
    private Vector2 cardsPosition;
    private Vector2 photosPosition;
    private bool isPhotoTab;
    private int pageIndex;

    public int PageIndex => pageIndex;
    public int PageCount => Mathf.Max(1, Mathf.CeilToInt((float)Entries.Length / Mathf.Max(1, slots.Length)));
    private AlbumEntryDefinition[] Entries => isPhotoTab ? photoEntries : cardEntries;

    protected override void Awake()
    {
        base.Awake();
        cardsPosition = ((RectTransform)cardsButton.transform).anchoredPosition;
        photosPosition = ((RectTransform)photosButton.transform).anchoredPosition;
        Bind(closeButton, CloseWithSound);
        Bind(returnButton, ReturnToList);
        Bind(previousButton, PreviousPage);
        Bind(nextButton, NextPage);
        Bind(cardsButton, ShowCards);
        Bind(photosButton, ShowPhotos);
    }

    protected override void OnShow()
    {
        SetCollection(GameServices.Album);
        ShowCards();
    }

    protected override void OnHide()
    {
        UnsubscribeCollection();
    }

    private void OnDestroy()
    {
        UnsubscribeCollection();
    }

    private void Update()
    {
        if (IsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            HandleBack();
        }
    }

    public void SetCollection(AlbumCollection target)
    {
        UnsubscribeCollection();
        collection = target;
        if (collection != null)
        {
            collection.Changed += Refresh;
        }

        if (IsOpen)
        {
            Refresh();
        }
    }

    public void ShowCards()
    {
        ChangeTab(false);
    }

    public void ShowPhotos()
    {
        ChangeTab(true);
    }

    public void PreviousPage()
    {
        ChangePage(pageIndex - 1);
    }

    public void NextPage()
    {
        ChangePage(pageIndex + 1);
    }

    public override bool HandleBack()
    {
        if (selectedEntry != null)
        {
            ReturnToList();
        }
        else
        {
            CloseWithSound();
        }

        return true;
    }

    private void UnsubscribeCollection()
    {
        if (collection != null)
        {
            collection.Changed -= Refresh;
        }

        collection = null;
    }

    private void ChangeTab(bool photos)
    {
        isPhotoTab = photos;
        pageIndex = 0;
        selectedEntry = null;
        Refresh();
        FocusFirstSlot();
    }

    private void ChangePage(int targetPage)
    {
        if (selectedEntry != null || targetPage < 0 || targetPage >= PageCount || targetPage == pageIndex)
        {
            return;
        }

        pageIndex = targetPage;
        Refresh();
        FocusFirstSlot();
        PlaySound(SoundId.UiSelect);
    }

    private void Refresh()
    {
        pageIndex = Mathf.Clamp(pageIndex, 0, PageCount - 1);
        bool showDetail = selectedEntry != null && collection != null && collection.IsAcquired(selectedEntry);
        if (!showDetail)
        {
            selectedEntry = null;
        }

        listRoot.SetActive(!showDetail);
        detailView.gameObject.SetActive(showDetail);
        previousButton.gameObject.SetActive(!showDetail && pageIndex > 0);
        nextButton.gameObject.SetActive(!showDetail && pageIndex < PageCount - 1);
        cardsVisual.SetSelected(!isPhotoTab);
        photosVisual.SetSelected(isPhotoTab);
        cardsButton.transform.SetParent(isPhotoTab ? tabBackLayer : tabFrontLayer, false);
        photosButton.transform.SetParent(isPhotoTab ? tabFrontLayer : tabBackLayer, false);
        ((RectTransform)cardsButton.transform).anchoredPosition =
            cardsPosition + (!isPhotoTab ? Vector2.right * selectedTabOffset : Vector2.zero);
        ((RectTransform)photosButton.transform).anchoredPosition =
            photosPosition + (isPhotoTab ? Vector2.right * selectedTabOffset : Vector2.zero);

        if (showDetail)
        {
            detailView.ShowEntry(selectedEntry, isPhotoTab);
            return;
        }

        for (int i = 0; i < slots.Length; i++)
        {
            int index = pageIndex * slots.Length + i;
            AlbumEntryDefinition entry = index < Entries.Length ? Entries[index] : null;
            slots[i].Bind(entry, collection != null && collection.IsAcquired(entry), OpenEntry);
        }
    }

    private void OpenEntry(AlbumEntryDefinition entry)
    {
        if (entry == null || collection == null || !collection.IsAcquired(entry))
        {
            return;
        }

        selectedEntry = entry;
        Refresh();
        Focus(returnButton);
        PlaySound(SoundId.UiConfirm);
    }

    private void ReturnToList()
    {
        selectedEntry = null;
        Refresh();
        FocusFirstSlot();
        PlaySound(SoundId.UiCancel);
    }

    private void CloseWithSound()
    {
        PlaySound(SoundId.UiCancel);
        Close();
    }

    private void FocusFirstSlot()
    {
        foreach (AlbumSlotView slot in slots)
        {
            Button button = slot.GetComponent<Button>();
            if (button.interactable)
            {
                Focus(button);
                return;
            }
        }

        Focus(closeButton);
    }

    private static void Bind(Button button, UnityAction action)
    {
        button.onClick.RemoveListener(action);
        button.onClick.AddListener(action);
    }

    private static void Focus(Button button)
    {
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(button.gameObject);
        }
    }

    private static void PlaySound(SoundId soundId)
    {
        if (GameServices.Audio != null)
        {
            GameServices.Audio.Play(soundId);
        }
    }
}
