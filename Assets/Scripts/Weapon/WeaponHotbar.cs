using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;

public class WeaponHotbar : MonoBehaviourPunCallbacks
{
    public const int SlotCount = 3;
    const string WeaponKey = "weapon";

    public static WeaponHotbar Local { get; private set; }

    [System.Serializable]
    public class WeaponVisual
    {
        public WeaponData weapon;

        [Tooltip("Model the owner sees (hands under the weapon camera)")]
        public GameObject firstPerson;

        [Tooltip("Model other players see. Optional")]
        public GameObject thirdPerson;
    }

    [Tooltip("Used when no slot is selected")]
    [SerializeField] WeaponData unarmed;

    [Tooltip("Every weapon the player can hold, with its models. Same order on all clients")]
    [SerializeField] WeaponVisual[] weapons;

    [SerializeField] KeyCode[] slotKeys = { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3 };
    [SerializeField] float inventoryCheckInterval = 0.25f;

    public event System.Action Changed;

    readonly WeaponData[] slots = new WeaponData[SlotCount];
    int selected = -1;
    WeaponData equipped;
    Animator equippedAnimator;
    float nextInventoryCheck;

    public int Selected => selected;
    public WeaponData Current => equipped != null ? equipped : unarmed;
    public WeaponData GetSlot(int index) => index >= 0 && index < SlotCount ? slots[index] : null;

    void Start()
    {
        if (photonView.IsMine)
        {
            Local = this;
            Equip(unarmed);
        }
        else
        {
            ApplyRemote(photonView.Owner);
        }
    }

    void OnDestroy()
    {
        if (Local == this) Local = null;
    }

    void Update()
    {
        if (!photonView.IsMine) return;

        if (!CursorController.IsVisible && !RecipeBookUI.IsOpen)
        {
            for (int i = 0; i < slotKeys.Length && i < SlotCount; i++)
                if (Input.GetKeyDown(slotKeys[i])) Select(i);
        }

        if (Time.time >= nextInventoryCheck)
        {
            nextInventoryCheck = Time.time + inventoryCheckInterval;
            ValidateSlots();
        }
    }

    void ValidateSlots()
    {
        if (InventoryManager.Instance == null) return;

        for (int i = 0; i < SlotCount; i++)
        {
            WeaponData weapon = slots[i];
            if (weapon == null || weapon.item == null) continue;
            if (!InventoryManager.Instance.HasItem(weapon.item)) ClearSlot(i);
        }
    }

    public bool IsWeapon(ResourceType item) => FindWeapon(item) != null;

    public bool EquipFromInventory(ResourceType item)
    {
        WeaponData weapon = FindWeapon(item);
        if (weapon == null) return false;

        int index = System.Array.IndexOf(slots, weapon);
        if (index < 0)
        {
            index = System.Array.IndexOf(slots, null);
            if (index < 0) index = selected >= 0 ? selected : 0;
            slots[index] = weapon;
        }

        selected = index;
        Equip(weapon);
        Changed?.Invoke();
        return true;
    }

    public bool AssignToSlot(ResourceType item, int index)
    {
        if (index < 0 || index >= SlotCount) return false;

        WeaponData weapon = FindWeapon(item);
        if (weapon == null) return false;

        int existing = System.Array.IndexOf(slots, weapon);
        if (existing >= 0 && existing != index) slots[existing] = null;

        slots[index] = weapon;

        if (selected == index || selected == existing)
        {
            selected = index;
            Equip(weapon);
        }

        Changed?.Invoke();
        return true;
    }

    public void ClearSlot(int index)
    {
        if (index < 0 || index >= SlotCount || slots[index] == null) return;

        slots[index] = null;
        if (selected == index)
        {
            selected = -1;
            Equip(unarmed);
        }

        Changed?.Invoke();
    }

    public void Select(int index)
    {
        if (index < 0 || index >= SlotCount) return;

        if (index == selected)
        {
            selected = -1;
            Equip(unarmed);
        }
        else
        {
            if (slots[index] == null) return;
            selected = index;
            Equip(slots[index]);
        }

        Changed?.Invoke();
    }

    void Equip(WeaponData weapon)
    {
        equipped = weapon;
        ShowModel(weapon, true);

        if (PhotonNetwork.InRoom)
            PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { { WeaponKey, IndexOf(weapon) } });
    }

    public void PlayAttack()
    {
        TriggerAttack();
        if (PhotonNetwork.InRoom) photonView.RPC(nameof(RPC_PlayAttack), RpcTarget.Others);
    }

    [PunRPC]
    void RPC_PlayAttack() => TriggerAttack();

    void TriggerAttack()
    {
        WeaponData weapon = Current;
        if (equippedAnimator != null && weapon != null && !string.IsNullOrEmpty(weapon.attackTrigger))
            equippedAnimator.SetTrigger(weapon.attackTrigger);
    }

    public override void OnPlayerPropertiesUpdate(Player target, Hashtable changed)
    {
        if (photonView.IsMine || target.ActorNumber != photonView.OwnerActorNr || !changed.ContainsKey(WeaponKey)) return;
        ApplyRemote(target);
    }

    void ApplyRemote(Player owner)
    {
        WeaponData weapon = unarmed;
        if (owner != null && owner.CustomProperties.TryGetValue(WeaponKey, out object value)
            && value is int index && index >= 0 && index < weapons.Length && weapons[index] != null)
            weapon = weapons[index].weapon;

        equipped = weapon;
        ShowModel(weapon, false);
    }

    void ShowModel(WeaponData weapon, bool firstPerson)
    {
        equippedAnimator = null;

        foreach (WeaponVisual visual in weapons)
        {
            if (visual == null) continue;

            bool on = visual.weapon == weapon;
            if (visual.firstPerson != null) visual.firstPerson.SetActive(on && firstPerson);
            if (visual.thirdPerson != null) visual.thirdPerson.SetActive(on && !firstPerson);

            if (!on) continue;
            GameObject model = firstPerson ? visual.firstPerson : visual.thirdPerson;
            if (model != null) equippedAnimator = model.GetComponentInChildren<Animator>(true);
        }
    }

    int IndexOf(WeaponData weapon)
    {
        for (int i = 0; i < weapons.Length; i++)
            if (weapons[i] != null && weapons[i].weapon == weapon) return i;
        return -1;
    }

    WeaponData FindWeapon(ResourceType item)
    {
        if (item == null) return null;

        foreach (WeaponVisual visual in weapons)
            if (visual != null && visual.weapon != null && visual.weapon.item == item)
                return visual.weapon;

        return null;
    }
}
