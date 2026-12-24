using Photon.Pun;
using UnityEngine;

public class HotbarUI : MonoBehaviour
{
    [Tooltip("Slot 1, 2, 3 in order")]
    [SerializeField] HotbarSlotUI[] slots;

    void Start()
    {
        PhotonView view = GetComponentInParent<PhotonView>();
        if (view != null && !view.IsMine) gameObject.SetActive(false);

        for (int i = 0; i < slots.Length; i++)
            if (slots[i] != null) slots[i].SetKey((i + 1).ToString());
    }

    void Update()
    {
        WeaponHotbar hotbar = WeaponHotbar.Local;

        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == null) continue;

            WeaponData weapon = hotbar != null ? hotbar.GetSlot(i) : null;
            if (weapon == null)
            {
                slots[i].Show(null, 0, false, false);
                continue;
            }

            ResourceType item = weapon.item;
            int count = item != null && InventoryManager.Instance != null
                ? InventoryManager.Instance.GetItemAmount(item)
                : 0;
            bool stackable = item != null && item.maxStack > 1;

            slots[i].Show(weapon.Icon, count, stackable, hotbar.Selected == i);
        }
    }
}
