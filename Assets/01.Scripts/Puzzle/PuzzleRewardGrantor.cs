using System.Collections.Generic;

public static class PuzzleRewardGrantor
{
    public static bool HasRewards(PuzzleDefinition definition)
    {
        IReadOnlyList<PuzzleReward> rewards = definition != null ? definition.Rewards : null;
        if (rewards == null)
        {
            return false;
        }

        for (int i = 0; i < rewards.Count; i++)
        {
            PuzzleReward reward = rewards[i];
            if (reward != null && reward.Item != null)
            {
                return true;
            }
        }

        return false;
    }

    public static bool CanGrantRewards(PuzzleDefinition definition, InventoryManager inventory)
    {
        IReadOnlyList<PuzzleReward> rewards = definition != null ? definition.Rewards : null;
        if (rewards == null || rewards.Count == 0)
        {
            return true;
        }

        if (inventory == null)
        {
            return false;
        }

        Dictionary<ItemDefinition, int> totals = new Dictionary<ItemDefinition, int>();
        for (int i = 0; i < rewards.Count; i++)
        {
            PuzzleReward reward = rewards[i];
            if (reward == null || reward.Item == null)
            {
                continue;
            }

            totals.TryGetValue(reward.Item, out int current);
            totals[reward.Item] = current + reward.Quantity;
        }

        foreach (KeyValuePair<ItemDefinition, int> pair in totals)
        {
            if (!inventory.CanAddItem(pair.Key, pair.Value))
            {
                return false;
            }
        }

        return true;
    }

    public static void GrantRewards(PuzzleDefinition definition, InventoryManager inventory)
    {
        GrantRewards(definition, inventory, null);
    }

    public static void GrantRewards(PuzzleDefinition definition, InventoryManager inventory, PuzzleController source)
    {
        IReadOnlyList<PuzzleReward> rewards = definition != null ? definition.Rewards : null;
        if (rewards == null || rewards.Count == 0 || inventory == null)
        {
            return;
        }

        for (int i = 0; i < rewards.Count; i++)
        {
            PuzzleReward reward = rewards[i];
            if (reward != null && reward.Item != null)
            {
                inventory.AddItem(reward.Item, reward.Quantity, source);
            }
        }
    }
}
