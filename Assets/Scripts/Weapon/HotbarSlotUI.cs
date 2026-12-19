using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HotbarSlotUI : MonoBehaviour
{
    [SerializeField] Image background;
    [SerializeField] Image itemImage;

    [Tooltip("Amount text. TextMeshPro or legacy Text")]
    [SerializeField] TMP_Text countText;
    [SerializeField] Text countLegacyText;

    [SerializeField] Color normalColor = new Color(1f, 1f, 1f, 0.45f);
    [SerializeField] Color selectedColor = new Color(1f, 0.85f, 0.4f, 1f);

    public void Show(Sprite icon, int count, bool showCount, bool isSelected)
    {
        if (itemImage != null)
        {
            itemImage.sprite = icon;
            itemImage.enabled = icon != null;
        }

        if (background != null)
            background.color = isSelected ? selectedColor : normalColor;

        SetCount(showCount && icon != null ? count.ToString() : null);
    }

    void SetCount(string value)
    {
        bool visible = !string.IsNullOrEmpty(value);

        if (countText != null)
        {
            if (countText.gameObject.activeSelf != visible) countText.gameObject.SetActive(visible);
            if (visible) countText.text = value;
        }

        if (countLegacyText != null)
        {
            if (countLegacyText.gameObject.activeSelf != visible) countLegacyText.gameObject.SetActive(visible);
            if (visible) countLegacyText.text = value;
        }
    }
}
