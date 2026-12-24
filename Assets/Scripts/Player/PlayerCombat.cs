using System.Collections;
using Photon.Pun;
using UnityEngine;

public class PlayerCombat : MonoBehaviourPun
{
    [SerializeField] Camera cam;

    [Header("Used when there is no WeaponHotbar")]
    [SerializeField] float reach = 3f;
    [SerializeField] int damage = 1;
    [SerializeField] float cooldown = 0.5f;

    [SerializeField] LayerMask hitMask;
    [Tooltip("Bushes are also hit this far from the crosshair, so punches do not pass through the leaves")]
    [SerializeField, Min(0f)] float bushHitRadius = 0.35f;
    [Tooltip("Only makes a sound when hit")]
    [SerializeField] LayerMask groundMask = 1 | 1 << 7;
    [SerializeField] WeaponHotbar hotbar;

    float nextAttack;

    NetworkHealth health;
    PlayerThrow thrower;

    void Awake()
    {
        if (hotbar == null) hotbar = GetComponent<WeaponHotbar>();
        health = GetComponent<NetworkHealth>();
        thrower = GetComponent<PlayerThrow>();
    }

    void Update()
    {
        if (!photonView.IsMine || cam == null || Time.time < nextAttack || !Input.GetMouseButtonDown(0)) return;
        if (health != null && health.IsDead) return;
        if (BuildPlacer.BlocksMouse || CursorController.IsVisible) return;
        if (thrower != null && thrower.IsBusy) return;
        if (hotbar != null) hotbar.PlayAttack();
    }

    public void Attack()
    {
        WeaponData weapon = hotbar != null ? hotbar.Current : null;
        
        DoHit(weapon);
    }

    void DoHit(WeaponData weapon)
    {
        float distance = weapon != null ? weapon.reach : reach;

        Transform origin = cam.transform;
        IDamageable target = Physics.Raycast(origin.position, origin.forward, out RaycastHit hit, distance, hitMask, QueryTriggerInteraction.Ignore)
            ? hit.collider.GetComponentInParent<IDamageable>()
            : FindBush(origin, distance);
        if (target == null)
        {
            KnockOnGround(origin, distance);
            return;
        }

        ResourceNode node = target as ResourceNode;
        if (node != null && node.Type != null && node.Type.needsTool && (weapon == null || weapon.IsBareHands))
        {
            if (SoundLibrary.Instance != null) Sfx.Play(SoundLibrary.Instance.hitWoodSoft, node.transform.position + Vector3.up * 0.8f);
            return;
        }

        int amount = weapon == null ? damage : node != null ? weapon.resourceDamage : weapon.damage;
        target.TakeHit(amount);
    }

    void KnockOnGround(Transform origin, float distance)
    {
        SoundLibrary library = SoundLibrary.Instance;
        if (library == null || !Physics.Raycast(origin.position, origin.forward, out RaycastHit hit, distance, groundMask, QueryTriggerInteraction.Ignore)) return;
        Surface surface = SurfaceProbe.Read(hit);
        if (surface == Surface.Rock) Sfx.Play(library.hitStone, hit.point);
        else if (surface == Surface.Wood) Sfx.Play(library.hitWoodSoft, hit.point);
        else Sfx.Play(library.Steps(surface), hit.point, 1.4f, 0.85f);
    }

    ResourceNode FindBush(Transform origin, float distance)
    {
        if (!Physics.SphereCast(origin.position, bushHitRadius, origin.forward, out RaycastHit hit, distance - bushHitRadius, hitMask, QueryTriggerInteraction.Ignore))
            return null;

        ResourceNode node = hit.collider.GetComponentInParent<ResourceNode>();
        return node != null && node.Type != null && !node.Type.needsTool ? node : null;
    }
}