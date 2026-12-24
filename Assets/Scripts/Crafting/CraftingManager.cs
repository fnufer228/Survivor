using System.Collections.Generic;
using UnityEngine;

public class CraftingManager : MonoBehaviour
{
    public static CraftingManager Instance { get; private set; }

    [SerializeField] private ItemPlacement itemPlacement;
    [SerializeField] private List<CraftingRecipe> recipes = new List<CraftingRecipe>();

    public ItemPlacement Placement => itemPlacement;

    private void Awake()
    {
        Instance = this;
    }

    public void GetOptions(List<CraftingRecipe> ready, List<CraftingRecipe> missing)
    {
        ready.Clear();
        missing.Clear();
        if (itemPlacement == null) return;

        foreach (CraftingRecipe recipe in recipes)
        {
            if (recipe == null || recipe.result == null || recipe.resultAmount <= 0 || recipe.ingredients.Count == 0) continue;
            if (CanCraft(recipe)) ready.Add(recipe);
            else if (UsesPlaced(recipe)) missing.Add(recipe);
        }
    }

    public bool CanCraft(CraftingRecipe recipe)
    {
        if (recipe == null || recipe.ingredients.Count == 0) return false;

        foreach (CraftingRecipe.Ingredient ingredient in recipe.ingredients)
            if (ingredient.item == null || ingredient.amount <= 0 || PlacedAmount(ingredient.item) < ingredient.amount) return false;
        return true;
    }

    private bool UsesPlaced(CraftingRecipe recipe)
    {
        foreach (CraftingRecipe.Ingredient ingredient in recipe.ingredients)
            if (ingredient.item != null && PlacedAmount(ingredient.item) > 0) return true;
        return false;
    }

    public int PlacedAmount(ResourceType item)
    {
        int amount = 0;
        if (itemPlacement == null) return amount;

        foreach (ResourceType placed in itemPlacement.PlacedItems)
            if (placed == item) amount++;
        return amount;
    }

    public bool Craft(CraftingRecipe recipe)
    {
        if (!CanCraft(recipe) || InventoryManager.Instance == null) return false;
        if (!InventoryManager.Instance.AddItem(recipe.result, recipe.resultAmount)) return false;

        foreach (CraftingRecipe.Ingredient ingredient in recipe.ingredients)
            itemPlacement.Consume(ingredient.item, ingredient.amount);
        return true;
    }
}