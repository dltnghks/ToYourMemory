using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class AlbumPhotoPageView : MonoBehaviour
{
    [SerializeField] private AlbumMemorySlotView[] slots = new AlbumMemorySlotView[0];
    [SerializeField] private GameObject[] oddPageDoodles = new GameObject[0];
    [SerializeField] private GameObject[] evenPageDoodles = new GameObject[0];

    public int SlotCount => slots.Length;
    public IReadOnlyList<AlbumMemorySlotView> Slots => slots;

    public void ShowDecorations(int pageIndex)
    {
        bool showEvenPageDoodles = pageIndex % 2 != 0;
        foreach (GameObject doodle in oddPageDoodles)
        {
            if (doodle != null)
            {
                doodle.SetActive(!showEvenPageDoodles);
            }
        }

        foreach (GameObject doodle in evenPageDoodles)
        {
            if (doodle != null)
            {
                doodle.SetActive(showEvenPageDoodles);
            }
        }
    }

    public void Bind(
        AlbumMemoryDefinition[] memories,
        int startIndex,
        AlbumCollection collection,
        Action<AlbumMemoryDefinition> onSelected)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == null)
            {
                continue;
            }

            int index = startIndex + i;
            AlbumMemoryDefinition memory = memories != null && index < memories.Length
                ? memories[index]
                : null;
            slots[i].Bind(memory, collection != null && collection.IsAcquired(memory), onSelected);
        }
    }
}
