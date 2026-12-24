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
    const string RunArmsLayer = "RunArms";
    const string WeaponRunLayer = "WeaponRun";
    const float WalkCarry = 0.6f;
    const float CarryBlendSpeed = 4.5f;
    const float RunArmsBlendSpeed = 8f;
    const float HoldPoseBlendSpeed = 8f;

    static readonly int RunningId = Animator.StringToHash("IsRunning");
    static readonly int CarryId = Animator.StringToHash("Carry");
    static readonly int RunWeaponId = Animator.StringToHash("RunWeapon");
    static readonly int AimId = Animator.StringToHash("Aim");
    static readonly int ThrowId = Animator.StringToHash("Throw");
    const float RemoteReleaseDelay = 0.2f;
    const float ThrowTime = 0.62f;

    public static WeaponHotbar Local { get; private set; }

    [System.Serializable]
    public class WeaponVisual
    {
        public WeaponData weapon;

        [Tooltip("Model the owner sees (hands under the weapon camera)")]
        public GameObject firstPerson;

        [Tooltip("Model other players see. Optional. Never the player itself")]
        public GameObject thirdPerson;

        [Tooltip("Weapon mesh in the first person hands. Hidden while a thrown weapon flies")]
        public GameObject firstPersonItem;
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
    [Tooltip("Seconds between two steps of the mouse wheel")]
    [SerializeField] float scrollInterval = 0.07f;

    public event System.Action Changed;

    readonly WeaponData[] slots = new WeaponData[SlotCount];
    int selected = -1;
    WeaponData equipped;
    Animator equippedAnimator;
    BodyArmPose equippedPose;
    float nextInventoryCheck;
    float nextScroll;
    bool handsBusy;
    bool punchRight;
    float nextPunchTime;
    float runArmsWeight;
    float throwUntil;
    WeaponData thrownWeapon;
    GameObject heldItem;
    AttackLunge lunge;
    PlayerMovement movement;
    float carry;

    public Animator EquippedAnimator => equippedAnimator;
    public int Selected => selected;
    public bool HandsBusy => handsBusy;
    public bool IsAiming { get; private set; }
    public bool IsThrowing => Time.time < throwUntil;
    public bool IsAttacking => equippedAnimator != null && equippedAnimator.isActiveAndEnabled && IsAttackPlaying(equippedAnimator);
    public WeaponData Current => equipped != null ? equipped : unarmed;
    public WeaponData GetSlot(int index) => index >= 0 && index < SlotCount ? slots[index] : null;

    void Awake() => movement = GetComponent<PlayerMovement>();

    void Start()
    {
        if (photonView.IsMine)
        {
            Local = this;
            lunge = GetComponent<AttackLunge>();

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
        BlendRunArms();
        BlendHoldPose();
        BlendCarry();
        if (!photonView.IsMine) return;

        if (!CursorController.IsVisible && !RecipeBookUI.IsOpen)
        {
            for (int i = 0; i < slotKeys.Length && i < SlotCount; i++)
                if (Input.GetKeyDown(slotKeys[i])) Select(i);

            float scroll = Input.mouseScrollDelta.y;
            if (scroll != 0f && Time.time >= nextScroll && !BuildPlacer.IsPlacing) Scroll(scroll > 0f ? -1 : 1);
        }

        if (Time.time >= nextInventoryCheck)
        {
            nextInventoryCheck = Time.time + inventoryCheckInterval;
            ValidateSlots();
        }
    }

    void BlendRunArms()
    {
        if (equippedAnimator == null || !equippedAnimator.isActiveAndEnabled) return;

        int layer = equippedAnimator.GetLayerIndex(RunArmsLayer);
        if (layer < 0) return;

        bool keepRunning = Current != unarmed && equippedAnimator.GetBool(RunningId);
        runArmsWeight = Mathf.MoveTowards(runArmsWeight, keepRunning ? 1f : 0f, RunArmsBlendSpeed * Time.deltaTime);
        equippedAnimator.SetLayerWeight(layer, runArmsWeight);
    }

    void BlendHoldPose()
    {
        if (equippedPose == null || equippedAnimator == null || !equippedAnimator.isActiveAndEnabled) return;

        float target = IsSwinging(equippedAnimator) || equippedAnimator.GetBool(RunningId) ? 0f : 1f;
        equippedPose.Weight = Mathf.MoveTowards(equippedPose.Weight, target, HoldPoseBlendSpeed * Time.deltaTime);
    }

    void BlendCarry()
    {
        if (equippedAnimator == null || !equippedAnimator.isActiveAndEnabled) return;

        if (equippedPose != null)
        {
            int layer = equippedAnimator.GetLayerIndex(WeaponRunLayer);
            if (layer < 0) return;
            equippedAnimator.SetLayerWeight(layer, 1f);
            equippedAnimator.SetFloat(RunWeaponId, Current != null && Current.attackTrigger == "Attack_Spear" ? 1f : 0f);
            return;
        }

        if (!photonView.IsMine)
        {
            int layer = equippedAnimator.GetLayerIndex(WeaponRunLayer);
            if (layer >= 0) equippedAnimator.SetLayerWeight(layer, 0f);
            return;
        }

        if (Current == unarmed) return;
        float target = !equippedAnimator.GetBool(RunningId) ? 0f : movement != null && movement.IsSprinting ? 1f : WalkCarry;
        carry = Mathf.MoveTowards(carry, target, CarryBlendSpeed * Time.deltaTime);
        equippedAnimator.SetFloat(CarryId, Mathf.SmoothStep(0f, 1f, carry));
    }

    bool IsSwinging(Animator animator)
    {
        int layer = animator.GetLayerIndex(ArmsLayer);
        if (layer < 0) return false;

        AnimatorStateInfo state = animator.IsInTransition(layer)
            ? animator.GetNextAnimatorStateInfo(layer)
            : animator.GetCurrentAnimatorStateInfo(layer);
        return !state.IsName(ArmsIdleState);
    }

    void ValidateSlots()
    {
        if (InventoryManager.Instance == null || IsThrowing) return;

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
            if (!PutInFreeSlot(visual.weapon)) continue;
            added = true;
            if (visual.weapon != thrownWeapon) continue;
            thrownWeapon = null;
            if (selected >= 0 || handsBusy) continue;
            selected = System.Array.IndexOf(slots, visual.weapon);
            Equip(visual.weapon);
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

    public void Scroll(int step)
    {
        if (handsBusy || IsAiming || IsThrowing) return;
        nextScroll = Time.time + scrollInterval;

        const int places = SlotCount + 1;
        int place = selected + 1;
        for (int i = 1; i < places; i++)
        {
            int next = ((place + step * i) % places + places) % places;
            if (next > 0 && slots[next - 1] == null) continue;
            Select(next > 0 ? next - 1 : selected);
            return;
        }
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

    public void SetAim(bool aim)
    {
        if (!photonView.IsMine || IsAiming == aim) return;
        ApplyAim(aim);
        if (PhotonNetwork.InRoom) photonView.RPC(nameof(RPC_Aim), RpcTarget.Others, aim);
    }

    [PunRPC]
    void RPC_Aim(bool aim) => ApplyAim(aim);

    void ApplyAim(bool aim)
    {
        IsAiming = aim;
        if (equippedAnimator != null && equippedAnimator.isActiveAndEnabled) equippedAnimator.SetBool(AimId, aim);
    }

    public void PlayThrow()
    {
        if (!photonView.IsMine || equippedAnimator == null || IsThrowing) return;
        throwUntil = Time.time + ThrowTime;
        thrownWeapon = Current;
        equippedAnimator.SetTrigger(ThrowId);
        PlaySwing(1f, 0.1f);
        if (PhotonNetwork.InRoom) photonView.RPC(nameof(RPC_PlayThrow), RpcTarget.Others);
    }

    [PunRPC]
    void RPC_PlayThrow()
    {
        if (equippedAnimator == null || !equippedAnimator.isActiveAndEnabled) return;
        equippedAnimator.SetTrigger(ThrowId);
        PlaySwing(1f, 0.1f);
        StartCoroutine(HideHeldItem(RemoteReleaseDelay));
    }

    public void HideThrown()
    {
        StartCoroutine(HideHeldItem(0f));
    }

    IEnumerator HideHeldItem(float delay)
    {
        GameObject item = heldItem;
        if (delay > 0f) yield return new WaitForSeconds(delay);
        SetItemVisible(item, false);
        yield return new WaitForSeconds(ThrowTime);
        SetItemVisible(item, true);
    }

    static void SetItemVisible(GameObject item, bool visible)
    {
        if (item == null) return;
        foreach (Renderer part in item.GetComponentsInChildren<Renderer>(true)) part.enabled = visible;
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
        PlaySwing(weapon == unarmed ? 0.55f : 1f, weapon == unarmed ? 0f : Mathf.Max(0f, weapon.hitDelay - 0.05f));
        StartCoroutine(ClearTrigger(equippedAnimator, trigger));
        if (lunge != null) lunge.Play(weapon, equippedAnimator.transform);
    }

    void PlaySwing(float loudness, float delay)
    {
        if (SoundLibrary.Instance != null) Sfx.Play(SoundLibrary.Instance.swing, transform.position + Vector3.up * 1.1f + transform.forward * 0.5f, loudness, 1f, delay);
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

        return animator.IsInTransition(layer) || !animator.GetCurrentAnimatorStateInfo(layer).IsName(ArmsIdleState);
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
        equippedPose = null;
        heldItem = null;
        IsAiming = false;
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
            if (model != null && !firstPerson) equippedPose = model.GetComponent<BodyArmPose>();
            if (equippedPose != null) equippedPose.Weight = 1f;
            heldItem = firstPerson ? visual.firstPersonItem : visual.thirdPerson;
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

    public WeaponData WeaponAt(int index)
    {
        return weapons != null && index >= 0 && index < weapons.Length && weapons[index] != null ? weapons[index].weapon : null;
    }

    public int IndexOf(WeaponData weapon)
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
