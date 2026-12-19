using System.Collections;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;

public class WeaponHotbar : MonoBehaviourPunCallbacks
{
    public const int SlotCount = 3;
    const string WeaponKey = "weapon";
    const string ArmsLayer = "Arms";
    const string ArmsIdleState = "Empty";

    public static WeaponHotbar Local { get; private set; }

    [System.Serializable]
    public class WeaponVisual
    {
        public WeaponData weapon;

        [Tooltip("Model the owner sees (hands under the weapon camera)")]
        public GameObject firstPerson;

        [Tooltip("Model other players see. Optional. Never the player itself")]
        public GameObject thirdPerson;
    }

    [Tooltip("Used when no slot is selected")]
    [SerializeField] WeaponData unarmed;

    [Tooltip("Every weapon the player can hold, with its models. Same order on all clients")]
    [SerializeField] WeaponVisual[] weapons;

    [Tooltip("Put into the slots on spawn. Weapons with an inventory item stay only while the item is in the inventory")]
    [SerializeField] WeaponData[] startingWeapons;

    [Tooltip("Weapons found in the inventory are put into free slots automatically")]
    [SerializeField] bool autoAssignFromInventory = true;

    [SerializeField] KeyCode[] slotKeys = { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3 };
    [SerializeField] float inventoryCheckInterval = 0.25f;

    public event System.Action Changed;

    readonly WeaponData[] slots = new WeaponData[SlotCount];
    int selected = -1;
    WeaponData equipped;
    Animator equippedAnimator;
    float nextInventoryCheck;
    bool handsBusy;
    bool punchRight;
    float nextPunchTime;

    public int Selected => selected;
    public bool HandsBusy => handsBusy;
    public WeaponData Current => equipped != null ? equipped : unarmed;
    public WeaponData GetSlot(int index) => index >= 0 && index < SlotCount ? slots[index] : null;

    void Start()
    {
        if (photonView.IsMine)
        {
            Local = this;

            if (startingWeapons != null)
                foreach (WeaponData weapon in startingWeapons)
                    PutInFreeSlot(weapon);

            Equip(unarmed);
            Changed?.Invoke();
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

        if (!autoAssignFromInventory || weapons == null) return;

        bool added = false;
        foreach (WeaponVisual visual in weapons)
        {
            if (visual == null || visual.weapon == null || visual.weapon.item == null) continue;
            if (System.Array.IndexOf(slots, visual.weapon) >= 0) continue;
            if (!InventoryManager.Instance.HasItem(visual.weapon.item)) continue;
            added |= PutInFreeSlot(visual.weapon);
        }

        if (added) Changed?.Invoke();
    }

    bool PutInFreeSlot(WeaponData weapon)
    {
        if (weapon == null || weapon == unarmed || System.Array.IndexOf(slots, weapon) >= 0) return false;

        int index = System.Array.IndexOf(slots, null);
        if (index < 0) return false;

        slots[index] = weapon;
        return true;
    }

    public bool IsWeapon(ResourceType item) => FindWeapon(item) != null;

    public bool EquipFromInventory(ResourceType item)
    {
        WeaponData weapon = FindWeapon(item);
        if (weapon == null || handsBusy) return false;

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

        if (!handsBusy && (selected == index || selected == existing))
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
        if (index < 0 || index >= SlotCount || handsBusy) return;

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

    public void SetHandsBusy(bool busy)
    {
        if (!photonView.IsMine || handsBusy == busy) return;

        handsBusy = busy;
        if (busy && selected >= 0)
        {
            selected = -1;
            Equip(unarmed);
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
        WeaponData weapon = Current;
        if (weapon == null || equippedAnimator == null || !equippedAnimator.isActiveAndEnabled) return;

        bool right = false;
        if (weapon == unarmed)
        {
            if (handsBusy || Time.time < nextPunchTime) return;

            nextPunchTime = Time.time + weapon.cooldown;
            right = punchRight;
            punchRight = !punchRight;
        }
        else if (IsAttackPlaying(equippedAnimator))
        {
            return;
        }

        TriggerAttack(right);
        if (PhotonNetwork.InRoom) photonView.RPC(nameof(RPC_PlayAttack), RpcTarget.Others, right);
    }

    [PunRPC]
    void RPC_PlayAttack(bool right) => TriggerAttack(right);

    void TriggerAttack(bool right)
    {
        WeaponData weapon = Current;
        if (equippedAnimator == null || weapon == null || string.IsNullOrEmpty(weapon.attackTrigger)) return;

        string trigger = weapon == unarmed && right ? "Attack_Right" : weapon.attackTrigger;
        equippedAnimator.SetTrigger(trigger);
        StartCoroutine(ClearTrigger(equippedAnimator, trigger));
    }

    IEnumerator ClearTrigger(Animator animator, string trigger)
    {
        yield return null;
        if (animator != null) animator.ResetTrigger(trigger);
    }

    bool IsAttackPlaying(Animator animator)
    {
        int layer = animator.GetLayerIndex(ArmsLayer);
        if (layer < 0) return false;

        if (animator.IsInTransition(layer))
            return !animator.GetNextAnimatorStateInfo(layer).IsName(ArmsIdleState);

        return !animator.GetCurrentAnimatorStateInfo(layer).IsName(ArmsIdleState);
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
        if (weapons == null) return;

        foreach (WeaponVisual visual in weapons)
        {
            if (visual == null) continue;

            bool on = visual.weapon == weapon;
            SetModelActive(visual.firstPerson, on && firstPerson);
            SetModelActive(visual.thirdPerson, on && !firstPerson);

            if (!on) continue;
            GameObject model = firstPerson ? visual.firstPerson : visual.thirdPerson;
            if (model != null && !IsOwnRoot(model)) equippedAnimator = model.GetComponentInChildren<Animator>(true);
        }

        if (!firstPerson && TryGetComponent(out PlayerBodyAnimator bodyAnimator) && bodyAnimator.Body != null)
            equippedAnimator = bodyAnimator.Body;
    }

    void SetModelActive(GameObject model, bool active)
    {
        if (model == null) return;

        if (IsOwnRoot(model))
        {
            Debug.LogError($"WeaponHotbar: weapon model '{model.name}' is the player or its parent. Assign the weapon model itself", this);
            return;
        }

        if (model.activeSelf != active) model.SetActive(active);
    }

    bool IsOwnRoot(GameObject model) => transform.IsChildOf(model.transform);

    int IndexOf(WeaponData weapon)
    {
        if (weapons == null) return -1;
        for (int i = 0; i < weapons.Length; i++)
            if (weapons[i] != null && weapons[i].weapon == weapon) return i;
        return -1;
    }

    WeaponData FindWeapon(ResourceType item)
    {
        if (item == null || weapons == null) return null;

        foreach (WeaponVisual visual in weapons)
            if (visual != null && visual.weapon != null && visual.weapon.item == item)
                return visual.weapon;

        return null;
    }
}
