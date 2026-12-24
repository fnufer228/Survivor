using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class CraftingUI : MonoBehaviour
{
    public static bool BlocksPointer { get; private set; }

    [Header("Gear")]
    [SerializeField] RectTransform gearRoot;
    [SerializeField] Button gearButton;
    [SerializeField] RectTransform gearIcon;
    [SerializeField] float gearSpeed = 60f;
    [Tooltip("Gear position on screen, relative to the centre of the cloth")]
    [SerializeField] Vector2 gearOffset = new Vector2(250f, 0f);

    [Header("List")]
    [SerializeField] RectTransform panel;
    [SerializeField] CraftingRowUI[] rows;
    [SerializeField] float topPadding = 26f;
    [SerializeField] float rowHeight = 108f;
    [SerializeField] float bottomPadding = 26f;

    readonly List<CraftingRecipe> _ready = new List<CraftingRecipe>();
    readonly List<CraftingRecipe> _missing = new List<CraftingRecipe>();

    ItemPlacement _placement;
    RectTransform _rect;
    bool _listOpen;
    int _shown;
    float _spin;

    void Awake()
    {
        _rect = (RectTransform)transform;
        gearButton.onClick.AddListener(ToggleList);
        SetActive(gearRoot, false);
        SetActive(panel, false);
    }

    void OnDisable()
    {
        BlocksPointer = false;
        _listOpen = false;
        SetActive(gearRoot, false);
        SetActive(panel, false);
    }

    void OnDestroy()
    {
        if (_placement != null) _placement.Changed -= Refresh;
    }

    void LateUpdate()
    {
        if (_placement == null && CraftingManager.Instance != null)
        {
            _placement = CraftingManager.Instance.Placement;
            if (_placement != null) _placement.Changed += Refresh;
        }

        bool hasItems = _placement != null && _placement.PlacedItems.Count > 0;
        if (!hasItems) _listOpen = false;

        SetActive(gearRoot, hasItems);
        SetActive(panel, _listOpen && _shown > 0);

        if (hasItems) MoveGear();
        BlocksPointer = hasItems && (Contains(gearRoot) || panel.gameObject.activeSelf && Contains(panel));
    }

    void MoveGear()
    {
        Vector3 screen = _placement.InventoryCamera.WorldToScreenPoint(_placement.CenterPoint.position);
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect, screen, null, out Vector2 local))
            gearRoot.anchoredPosition = local + gearOffset;

        bool hot = _listOpen || Contains(gearRoot);
        _spin = Mathf.MoveTowards(_spin, hot ? 1f : 0f, Time.deltaTime * 4f);
        gearIcon.Rotate(0f, 0f, -gearSpeed * _spin * Time.deltaTime);
        gearRoot.localScale = Vector3.one * (1f + 0.08f * _spin);
        if (_listOpen) panel.anchoredPosition = gearRoot.anchoredPosition + new Vector2(gearRoot.sizeDelta.x * 0.5f + 18f, 0f);
    }

    static bool Contains(RectTransform target) => RectTransformUtility.RectangleContainsScreenPoint(target, Input.mousePosition, null);

    static void SetActive(RectTransform target, bool active)
    {
        if (target.gameObject.activeSelf != active) target.gameObject.SetActive(active);
    }

    public void ToggleList()
    {
        _listOpen = !_listOpen;
        if (_listOpen) Refresh();
    }

    void Refresh()
    {
        if (!_listOpen || CraftingManager.Instance == null) return;

        CraftingManager.Instance.GetOptions(_ready, _missing);
        int shown = 0;
        foreach (CraftingRecipe recipe in _ready)
            if (shown < rows.Length) rows[shown++].Show(recipe, true, Craft);
        foreach (CraftingRecipe recipe in _missing)
            if (shown < rows.Length) rows[shown++].Show(recipe, false, Craft);
        for (int i = shown; i < rows.Length; i++) rows[i].Hide();

        _shown = shown;
        panel.sizeDelta = new Vector2(panel.sizeDelta.x, topPadding + shown * rowHeight + bottomPadding);
    }

    void Craft(CraftingRecipe recipe)
    {
        if (CraftingManager.Instance.Craft(recipe)) Refresh();
    }
}