using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CraftingRowUI : MonoBehaviour
{
    [Serializable]
    public class Cost
    {
        public GameObject root;
        public Image icon;
        public TMP_Text amount;
    }

    [SerializeField] Button button;
    [SerializeField] CanvasGroup group;
    [SerializeField] Image icon;
    [SerializeField] TMP_Text title;
    [SerializeField] Cost[] costs;
    [SerializeField] Color enoughColor = new Color(0.66f, 0.9f, 0.45f);
    [SerializeField] Color missingColor = new Color(1f, 0.5f, 0.4f);

    public void Show(CraftingRecipe recipe, bool ready, Action<CraftingRecipe> clicked)
    {
        gameObject.SetActive(true);
        icon.sprite = recipe.result.icon;
        icon.enabled = recipe.result.icon != null;
        title.text = string.IsNullOrEmpty(recipe.title) ? recipe.result.displayName : recipe.title;
        group.alpha = ready ? 1f : 0.55f;
        button.interactable = ready;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() => clicked(recipe));

        for (int i = 0; i < costs.Length; i++)
        {
            bool used = i < recipe.ingredients.Count && recipe.ingredients[i].item != null;
            costs[i].root.SetActive(used);
            if (!used) continue;

            CraftingRecipe.Ingredient ingredient = recipe.ingredients[i];
            int placed = CraftingManager.Instance.PlacedAmount(ingredient.item);
            costs[i].icon.sprite = ingredient.item.icon;
            costs[i].amount.text = Mathf.Min(placed, ingredient.amount) + "/" + ingredient.amount;
            costs[i].amount.color = placed >= ingredient.amount ? enoughColor : missingColor;
        }
    }

    public void Hide() => gameObject.SetActive(false);
}