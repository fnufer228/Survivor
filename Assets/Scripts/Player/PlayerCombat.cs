using System.Collections;
using Photon.Pun;
using UnityEngine;

public class PlayerCombat : MonoBehaviourPun
{
    [SerializeField] Camera cam;
    [SerializeField] float reach = 3f;
    [SerializeField] int damage = 1;
    [SerializeField] float cooldown = 0.5f;
    [SerializeField] LayerMask hitMask;
    [SerializeField] private WeaponHotbar hotbar;

    float nextAttack;

    void Update()
    {
        if (!photonView.IsMine || Time.time < nextAttack || !Input.GetMouseButtonDown(0) || BuildPlacer.BlocksMouse) return;
        

        WeaponData weapon = hotbar.Current;
        if (weapon = null) return;
        nextAttack = Time.time + weapon.cooldown;
        hotbar.PlayAttack();
        
        if (weapon.hitDelay > 0f) StartCoroutine(HitAfter(weapon, weapon.hitDelay));
        else DoHit(weapon);
    }
    IEnumerator HitAfter(WeaponData weapon, float delay)
    {
        yield return new WaitForSeconds(delay);
        DoHit(weapon);
        
    }

    void DoHit(WeaponData weapon)
    {
        Transform origin = cam.transform;
        if (!Physics.Raycast(origin.position, origin.forward, out RaycastHit hit, weapon.reach, hitMask, QueryTriggerInteraction.Ignore))
            return;

        IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
        if (target == null) return;

        int damage = target is ResourceNode ? weapon.resourceDamage : weapon.damage;
        target.TakeHit(damage);
    }
}
