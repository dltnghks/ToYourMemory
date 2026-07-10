using System;
using UnityEngine;

[Serializable]
public sealed class PuzzleReward
{
    [SerializeField] private ItemDefinition item;
    [Min(1)]
    [SerializeField] private int quantity = 1;

    public ItemDefinition Item => item;
    public int Quantity => Mathf.Max(1, quantity);
}
