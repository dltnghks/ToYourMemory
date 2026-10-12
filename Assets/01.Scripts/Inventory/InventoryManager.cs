using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

[DisallowMultipleComponent]
public sealed class InventoryManager : MonoBehaviour
{
    [SerializeField] private List<ItemCombinationRecipe> combinationRecipes = new List<ItemCombinationRecipe>();
    [SerializeField] private string recipeResourcesPath = "Inventory/Recipes";

    private readonly Dictionary<ItemDefinition, int> quantities = new Dictionary<ItemDefinition, int>();
    private readonly Dictionary<ItemDefinition, IInventoryItemData> itemData =
        new Dictionary<ItemDefinition, IInventoryItemData>();
    private readonly List<ItemDefinition> acquisitionOrder = new List<ItemDefinition>();
    private readonly List<InventoryItemStack> snapshot = new List<InventoryItemStack>();

    public IReadOnlyList<InventoryItemStack> Items
    {
        get
        {
            RebuildSnapshot();
            return snapshot;
        }
    }

    private void Awake()
    {
        LoadRecipesFromResources();
#if UNITY_EDITOR
        AutoAssignRecipesInEditor();
#endif
    }

    public int GetQuantity(ItemDefinition item)
    {
        if (item == null)
        {
            return 0;
        }

        return quantities.TryGetValue(item, out int quantity) ? quantity : 0;
    }

    public bool HasItem(ItemDefinition item, int quantity = 1)
    {
        return item != null && GetQuantity(item) >= Mathf.Max(1, quantity);
    }

    public InventoryItemStack GetItemStack(ItemDefinition item)
    {
        int quantity = GetQuantity(item);
        if (item == null || quantity <= 0)
        {
            return default;
        }

        itemData.TryGetValue(item, out IInventoryItemData data);
        return new InventoryItemStack(item, quantity, data);
    }

    public bool SetItemData(ItemDefinition item, IInventoryItemData data)
    {
        if (!HasItem(item) || data == null)
        {
            return false;
        }

        itemData[item] = data;
        EventBus.Publish(new InventoryChangedEvent(this));
        return true;
    }

    public bool TryGetItemData<T>(ItemDefinition item, out T data) where T : class, IInventoryItemData
    {
        if (HasItem(item) && itemData.TryGetValue(item, out IInventoryItemData storedData))
        {
            data = storedData as T;
            return data != null;
        }

        data = null;
        return false;
    }

    public bool AddItem(ItemDefinition item, int quantity = 1)
    {
        return AddItem(item, quantity, null);
    }

    public bool AddItem(ItemDefinition item, int quantity, UnityEngine.Object source)
    {
        if (item == null)
        {
            return false;
        }

        int amount = Mathf.Max(1, quantity);
        int current = GetQuantity(item);
        int next = Mathf.Min(current + amount, item.MaxStack);
        if (next == current)
        {
            return false;
        }

        if (current == 0)
        {
            acquisitionOrder.Add(item);
        }

        quantities[item] = next;
        PublishChanged(item, next);
        EventBus.Publish(new ItemAcquiredEvent(item, next - current, source));
        GameServices.Audio?.Play(SoundId.ItemAcquired);
        return true;
    }

    public bool CanAddItem(ItemDefinition item, int quantity = 1)
    {
        if (item == null)
        {
            return false;
        }

        int amount = Mathf.Max(1, quantity);
        return GetQuantity(item) + amount <= item.MaxStack;
    }

    public bool RemoveItem(ItemDefinition item, int quantity = 1)
    {
        if (item == null)
        {
            return false;
        }

        int amount = Mathf.Max(1, quantity);
        int current = GetQuantity(item);
        if (current < amount)
        {
            return false;
        }

        int next = current - amount;
        if (next <= 0)
        {
            quantities.Remove(item);
            itemData.Remove(item);
            acquisitionOrder.Remove(item);
        }
        else
        {
            quantities[item] = next;
        }

        PublishChanged(item, next);
        return true;
    }

    public bool UseItem(ItemDefinition item, int quantity = 1)
    {
        return RemoveItem(item, quantity);
    }

    public void Clear()
    {
        if (quantities.Count == 0)
        {
            return;
        }

        quantities.Clear();
        itemData.Clear();
        acquisitionOrder.Clear();
        RebuildSnapshot();
        EventBus.Publish(new InventoryChangedEvent(this));
    }

    public bool HasRequirements(IReadOnlyList<InventoryRequirement> requirements)
    {
        if (requirements == null)
        {
            return true;
        }

        Dictionary<ItemDefinition, int> requiredQuantities = new Dictionary<ItemDefinition, int>();
        for (int i = 0; i < requirements.Count; i++)
        {
            InventoryRequirement requirement = requirements[i];
            if (requirement == null || requirement.Item == null)
            {
                continue;
            }

            requiredQuantities.TryGetValue(requirement.Item, out int currentRequired);
            requiredQuantities[requirement.Item] = currentRequired + requirement.Quantity;
        }

        foreach (KeyValuePair<ItemDefinition, int> pair in requiredQuantities)
        {
            if (!HasItem(pair.Key, pair.Value))
            {
                return false;
            }
        }

        return true;
    }

    public bool TryConsumeRequirements(IReadOnlyList<InventoryRequirement> requirements)
    {
        if (!HasRequirements(requirements))
        {
            return false;
        }

        if (requirements == null)
        {
            return true;
        }

        Dictionary<ItemDefinition, int> consumeQuantities = new Dictionary<ItemDefinition, int>();
        for (int i = 0; i < requirements.Count; i++)
        {
            InventoryRequirement requirement = requirements[i];
            if (requirement == null || !requirement.ConsumeOnUse || requirement.Item == null)
            {
                continue;
            }

            consumeQuantities.TryGetValue(requirement.Item, out int currentConsume);
            consumeQuantities[requirement.Item] = currentConsume + requirement.Quantity;
        }

        foreach (KeyValuePair<ItemDefinition, int> pair in consumeQuantities)
        {
            RemoveItem(pair.Key, pair.Value);
        }

        return true;
    }

    public bool TryApplyRecipe(ItemCombinationRecipe recipe)
    {
        return recipe != null && recipe.TryApply(this);
    }

    public bool TryFindCombination(ItemDefinition first, ItemDefinition second, out ItemCombinationRecipe resultRecipe)
    {
        for (int i = 0; i < combinationRecipes.Count; i++)
        {
            ItemCombinationRecipe recipe = combinationRecipes[i];
            if (recipe == null || !MatchesPair(recipe, first, second) || !recipe.CanApply(this))
            {
                continue;
            }

            resultRecipe = recipe;
            return true;
        }

        resultRecipe = null;
        return false;
    }

    public bool TryCombine(ItemDefinition first, ItemDefinition second, out InventoryItemStack result)
    {
        if (TryFindCombination(first, second, out ItemCombinationRecipe recipe) && recipe.TryApply(this))
        {
            InventoryItemStack outputStack = GetItemStack(recipe.OutputItem);
            result = new InventoryItemStack(recipe.OutputItem, recipe.OutputQuantity, outputStack.Data);
            return true;
        }

        result = default;
        return false;
    }

    private bool MatchesPair(ItemCombinationRecipe recipe, ItemDefinition first, ItemDefinition second)
    {
        IReadOnlyList<InventoryRequirement> inputs = recipe.Inputs;
        if (inputs == null || inputs.Count != 2)
        {
            return false;
        }

        ItemDefinition inputA = inputs[0]?.Item;
        ItemDefinition inputB = inputs[1]?.Item;
        return (inputA == first && inputB == second) || (inputA == second && inputB == first);
    }

    private void PublishChanged(ItemDefinition item, int quantity)
    {
        RebuildSnapshot();
        EventBus.Publish(new ItemQuantityChangedEvent(item, quantity));
        EventBus.Publish(new InventoryChangedEvent(this));
    }

    private void RebuildSnapshot()
    {
        snapshot.Clear();
        for (int i = 0; i < acquisitionOrder.Count; i++)
        {
            ItemDefinition item = acquisitionOrder[i];
            if (item != null && GetQuantity(item) > 0)
            {
                snapshot.Add(GetItemStack(item));
            }
        }
    }

    private void LoadRecipesFromResources()
    {
        if (string.IsNullOrWhiteSpace(recipeResourcesPath))
        {
            return;
        }

        ItemCombinationRecipe[] recipes = Resources.LoadAll<ItemCombinationRecipe>(recipeResourcesPath);
        for (int i = 0; i < recipes.Length; i++)
        {
            AddRecipeIfMissing(recipes[i]);
        }
    }

    private void AddRecipeIfMissing(ItemCombinationRecipe recipe)
    {
        if (recipe != null && !combinationRecipes.Contains(recipe))
        {
            combinationRecipes.Add(recipe);
        }
    }

#if UNITY_EDITOR
    private void AutoAssignRecipesInEditor()
    {
        string[] guids = AssetDatabase.FindAssets("t:ItemCombinationRecipe");
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            ItemCombinationRecipe recipe = AssetDatabase.LoadAssetAtPath<ItemCombinationRecipe>(path);
            AddRecipeIfMissing(recipe);
        }
    }
#endif
}
