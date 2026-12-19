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
    [SerializeField] WeaponHotbar hotbar;

    float nextAttack;

    NetworkHealth health;

    void Awake()
    {
        if (hotbar == null) hotbar = GetComponent<WeaponHotbar>();
        health = GetComponent<NetworkHealth>();
    }

    void Update()
    {
        if (!photonView.IsMine || cam == null || Time.time < nextAttack || !Input.GetMouseButtonDown(0)) return;
        if (health != null && health.IsDead) return;
        if (BuildPlacer.BlocksMouse || CursorController.IsVisible) return;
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
        if (!Physics.Raycast(origin.position, origin.forward, out RaycastHit hit, distance, hitMask, QueryTriggerInteraction.Ignore))
            return;

        IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
        if (target == null) return;

        int amount = weapon == null ? damage : target is ResourceNode ? weapon.resourceDamage : weapon.damage;
        target.TakeHit(amount);
    }
}
