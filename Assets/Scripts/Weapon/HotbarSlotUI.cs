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

    [Header("Look")]
    [SerializeField] Sprite normalSprite;
    [SerializeField] Sprite selectedSprite;
    [SerializeField] Color emptyColor = new Color(1f, 1f, 1f, 0.7f);
    [SerializeField] float selectedScale = 1.12f;
    [SerializeField] float scaleSpeed = 1.5f;

    [Header("Key badge")]
    [SerializeField] Image keyBadge;
    [SerializeField] TMP_Text keyText;
    [SerializeField] Color keyColor = new Color(0.93f, 0.89f, 0.74f, 1f);
    [SerializeField] Color keySelectedColor = new Color(1f, 0.78f, 0.3f, 1f);

    public void SetKey(string key)
    {
        if (keyText != null) keyText.text = key;
    }

    public void Show(Sprite icon, int count, bool showCount, bool isSelected)
    {
        if (itemImage != null)
        {
            itemImage.sprite = icon;
            itemImage.enabled = icon != null;
        }

        if (background != null)
        {
            background.sprite = isSelected ? selectedSprite : normalSprite;
            background.color = icon != null ? Color.white : emptyColor;
        }

        if (keyBadge != null) keyBadge.color = isSelected ? keySelectedColor : keyColor;

        float scale = Mathf.MoveTowards(transform.localScale.x, isSelected ? selectedScale : 1f, scaleSpeed * Time.unscaledDeltaTime);
        transform.localScale = new Vector3(scale, scale, 1f);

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
