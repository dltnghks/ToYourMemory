using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public static class ContentIdValidator
{
    private const string MenuPath = "Tools/ToYourMemory/Validate Content IDs";
    private static readonly Regex IdPattern = new Regex("^[a-z0-9][a-z0-9._-]*$", RegexOptions.Compiled);

    [MenuItem(MenuPath)]
    public static void ValidateContentIds()
    {
        int errorCount = 0;
        int warningCount = 0;

        ItemDefinition[] items = LoadAssets<ItemDefinition>();
        ItemCombinationRecipe[] recipes = LoadAssets<ItemCombinationRecipe>();
        PuzzleDefinition[] puzzles = LoadAssets<PuzzleDefinition>();

        ValidateItemDefinitions(items, ref errorCount, ref warningCount);
        ValidateRecipes(recipes, ref errorCount, ref warningCount);
        ValidatePuzzles(puzzles, ref errorCount, ref warningCount);

        if (errorCount > 0)
        {
            Debug.LogError($"Content ID validation failed: {errorCount} errors, {warningCount} warnings.");
            return;
        }

        if (warningCount > 0)
        {
            Debug.LogWarning($"Content ID validation passed with {warningCount} warnings.");
            return;
        }

        Debug.Log("Content ID validation passed.");
    }

    private static void ValidateItemDefinitions(ItemDefinition[] items, ref int errorCount, ref int warningCount)
    {
        Dictionary<string, ItemDefinition> itemById = new Dictionary<string, ItemDefinition>();

        foreach (ItemDefinition item in items)
        {
            if (item == null)
            {
                continue;
            }

            ValidateRequiredId("Item", item, item.ItemId, itemById, ref errorCount);
            ValidateLocalizedText("Item display name", item, item.DisplayNameText, ref warningCount);
            ValidateLocalizedText("Item description", item, item.DescriptionText, ref warningCount);
        }
    }

    private static void ValidateRecipes(ItemCombinationRecipe[] recipes, ref int errorCount, ref int warningCount)
    {
        Dictionary<string, ItemCombinationRecipe> recipeById = new Dictionary<string, ItemCombinationRecipe>();

        foreach (ItemCombinationRecipe recipe in recipes)
        {
            if (recipe == null)
            {
                continue;
            }

            ValidateRequiredId("Recipe", recipe, recipe.RecipeId, recipeById, ref errorCount);

            if (recipe.Inputs == null || recipe.Inputs.Count == 0)
            {
                LogError(recipe, "Recipe has no inputs.", ref errorCount);
            }
            else
            {
                for (int i = 0; i < recipe.Inputs.Count; i++)
                {
                    InventoryRequirement input = recipe.Inputs[i];
                    if (input == null || input.Item == null)
                    {
                        LogError(recipe, $"Recipe input {i} has no item.", ref errorCount);
                    }
                }
            }

            if (recipe.OutputItem == null)
            {
                LogError(recipe, "Recipe has no output item.", ref errorCount);
            }
        }
    }

    private static void ValidatePuzzles(PuzzleDefinition[] puzzles, ref int errorCount, ref int warningCount)
    {
        Dictionary<string, PuzzleDefinition> puzzleById = new Dictionary<string, PuzzleDefinition>();

        foreach (PuzzleDefinition puzzle in puzzles)
        {
            if (puzzle == null)
            {
                continue;
            }

            ValidateRequiredId("Puzzle", puzzle, puzzle.PuzzleId, puzzleById, ref errorCount);
            ValidateLocalizedText("Puzzle display name", puzzle, puzzle.DisplayNameText, ref warningCount);
            ValidateLocalizedText("Puzzle missing requirements message", puzzle, puzzle.MissingRequirementsMessage, ref warningCount);
            ValidateLocalizedText("Puzzle reward blocked message", puzzle, puzzle.RewardBlockedMessage, ref warningCount);

            ValidateRequirements(puzzle, puzzle.StartRequirements, "start requirement", ref errorCount);
            ValidateRewards(puzzle, puzzle.Rewards, ref errorCount);
        }
    }

    private static void ValidateRequirements(Object owner, IReadOnlyList<InventoryRequirement> requirements, string label, ref int errorCount)
    {
        if (requirements == null)
        {
            return;
        }

        for (int i = 0; i < requirements.Count; i++)
        {
            InventoryRequirement requirement = requirements[i];
            if (requirement == null || requirement.Item == null)
            {
                LogError(owner, $"{label} {i} has no item.", ref errorCount);
            }
        }
    }

    private static void ValidateRewards(PuzzleDefinition puzzle, IReadOnlyList<PuzzleReward> rewards, ref int errorCount)
    {
        if (rewards == null)
        {
            return;
        }

        for (int i = 0; i < rewards.Count; i++)
        {
            PuzzleReward reward = rewards[i];
            if (reward == null || reward.Item == null)
            {
                LogError(puzzle, $"reward {i} has no item.", ref errorCount);
            }
        }
    }

    private static void ValidateRequiredId<T>(string label, T asset, string id, Dictionary<string, T> assetsById, ref int errorCount)
        where T : Object
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            LogError(asset, $"{label} id is empty.", ref errorCount);
            return;
        }

        if (id.Trim() != id)
        {
            LogError(asset, $"{label} id has leading or trailing whitespace: '{id}'.", ref errorCount);
        }

        if (!IdPattern.IsMatch(id))
        {
            LogError(asset, $"{label} id has invalid characters: '{id}'. Use lowercase letters, digits, '.', '_' or '-'.", ref errorCount);
        }

        if (assetsById.TryGetValue(id, out T duplicate))
        {
            LogError(asset, $"{label} id is duplicated: '{id}'. First asset: {GetAssetPath(duplicate)}", ref errorCount);
            return;
        }

        assetsById.Add(id, asset);
    }

    private static void ValidateLocalizedText(string label, Object owner, LocalizedText text, ref int warningCount)
    {
        if (text.IsEmpty)
        {
            LogWarning(owner, $"{label} has no localization key or fallback.", ref warningCount);
            return;
        }

        if (text.HasKey && !IdPattern.IsMatch(text.Key))
        {
            LogWarning(owner, $"{label} key has invalid characters: '{text.Key}'.", ref warningCount);
        }

        if (string.IsNullOrWhiteSpace(text.Fallback))
        {
            LogWarning(owner, $"{label} fallback is empty.", ref warningCount);
        }
    }

    private static T[] LoadAssets<T>() where T : Object
    {
        string[] guids = AssetDatabase.FindAssets($"t:{typeof(T).Name}");
        List<T> assets = new List<T>(guids.Length);

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                assets.Add(asset);
            }
        }

        return assets.ToArray();
    }

    private static void LogError(Object context, string message, ref int errorCount)
    {
        errorCount++;
        Debug.LogError($"{message} ({GetAssetPath(context)})", context);
    }

    private static void LogWarning(Object context, string message, ref int warningCount)
    {
        warningCount++;
        Debug.LogWarning($"{message} ({GetAssetPath(context)})", context);
    }

    private static string GetAssetPath(Object asset)
    {
        return asset != null ? AssetDatabase.GetAssetPath(asset) : "<null>";
    }
}

[CustomEditor(typeof(DataRegistry))]
public sealed class DataRegistryEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space();
        if (GUILayout.Button("Validate Content IDs"))
        {
            ContentIdValidator.ValidateContentIds();
        }

        if (GUILayout.Button("Open Chapter Content Editor"))
        {
            ChapterContentEditorWindow.Open();
        }
    }
}
