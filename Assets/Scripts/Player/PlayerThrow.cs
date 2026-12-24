using Photon.Pun;
using UnityEngine;

public class PlayerThrow : MonoBehaviourPun
{
    [SerializeField] Camera cam;
    [SerializeField] WeaponHotbar hotbar;
    [SerializeField] GameObject hint;
    [Tooltip("Where the weapon leaves the hand, relative to the camera")]
    [SerializeField] Vector3 releaseOffset = new Vector3(0.2f, -0.05f, 0.5f);
    [Tooltip("Seconds of aiming before a throw is allowed")]
    [SerializeField] float minAimTime = 0.3f;
    [Tooltip("The weapon flies after this time even without the animation event")]
    [SerializeField] float releaseTimeout = 0.35f;
    [SerializeField] float fovSpeed = 8f;
    [SerializeField] float aimRange = 60f;
    [SerializeField] LayerMask aimMask = ~0;

    NetworkHealth _health;
    WeaponData _thrown;
    float _baseFov;
    float _aimStart;
    float _releaseBy;

    public bool IsBusy => hotbar != null && (hotbar.IsAiming || hotbar.IsThrowing);

    void Awake()
    {
        if (hotbar == null) hotbar = GetComponent<WeaponHotbar>();
        _health = GetComponent<NetworkHealth>();
        if (cam != null) _baseFov = cam.fieldOfView;
        if (hint != null) hint.SetActive(false);
    }

    void Update()
    {
        if (!photonView.IsMine || cam == null || hotbar == null) return;
        Tick(Input.GetMouseButton(1), Input.GetMouseButtonDown(0));
    }

    void Tick(bool aimHeld, bool firePressed)
    {
        if (_thrown != null && Time.time >= _releaseBy) Release();

        WeaponData weapon = hotbar.Current;
        bool canAim = weapon != null && weapon.throwable && weapon.projectile != null
            && (_health == null || !_health.IsDead)
            && !hotbar.HandsBusy && !BuildPlacer.BlocksMouse && !CursorController.IsVisible && !RecipeBookUI.IsOpen;
        bool aim = canAim && !hotbar.IsThrowing && aimHeld && (hotbar.IsAiming || !hotbar.IsAttacking);

        bool ready = hotbar.IsAiming && !hotbar.IsThrowing && Time.time - _aimStart >= minAimTime;
        if (canAim && ready && (!aimHeld || firePressed)) StartThrow();
        else if (aim && !hotbar.IsAiming) _aimStart = Time.time;

        if (!hotbar.IsThrowing || !canAim) hotbar.SetAim(aim);
        if (hint != null && hint.activeSelf != aim) hint.SetActive(aim);

        float fov = aim ? weapon.aimFov : _baseFov;
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, 1f - Mathf.Exp(-fovSpeed * Time.deltaTime));
    }

    public void StartThrow()
    {
        _thrown = hotbar.Current;
        _releaseBy = Time.time + releaseTimeout;
        hotbar.PlayThrow();
    }

    public void Release()
    {
        if (!photonView.IsMine || _thrown == null) return;

        WeaponData weapon = _thrown;
        _thrown = null;
        if (weapon.item != null && (InventoryManager.Instance == null || !InventoryManager.Instance.RemoveItem(weapon.item))) return;

        hotbar.HideThrown();
        hotbar.SetAim(false);

        Transform view = cam.transform;
        Vector3 origin = view.TransformPoint(releaseOffset);
        if (Physics.Linecast(view.position, origin, aimMask, QueryTriggerInteraction.Ignore)) origin = view.position;
        Vector3 target = Physics.Raycast(view.position, view.forward, out RaycastHit hit, aimRange, aimMask, QueryTriggerInteraction.Ignore) && hit.distance > 2f
            ? hit.point
            : view.position + view.forward * aimRange;
        Vector3 velocity = (target - origin).normalized * weapon.throwSpeed;

        Launch(weapon, origin, velocity, true);
        if (PhotonNetwork.InRoom) photonView.RPC(nameof(RPC_Throw), RpcTarget.Others, hotbar.IndexOf(weapon), origin, velocity);
    }

    [PunRPC]
    void RPC_Throw(int weaponIndex, Vector3 origin, Vector3 velocity)
    {
        WeaponData weapon = hotbar != null ? hotbar.WeaponAt(weaponIndex) : null;
        if (weapon != null) Launch(weapon, origin, velocity, false);
    }

    static void Launch(WeaponData weapon, Vector3 origin, Vector3 velocity, bool owner)
    {
        if (weapon.projectile == null) return;
        Instantiate(weapon.projectile, origin, Quaternion.LookRotation(velocity)).Launch(weapon, velocity, owner);
    }
}