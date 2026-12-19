using UnityEngine;

[CreateAssetMenu(menuName = "Game/Weapon")]
public class WeaponData : ScriptableObject
{
    [Tooltip("Inventory item this weapon is. Leave empty for bare hands")]
    public ResourceType item;

    public string displayName = "Axe";

    [Tooltip("Optional. If empty, the item icon is used")]
    public Sprite icon;

    [Header("Attack")]
    [Tooltip("Damage to enemies and buildings")]
    [Min(1)] public int damage = 10;

    [Tooltip("Damage to trees and bushes (hits)")]
    [Min(1)] public int resourceDamage = 1;

    [Min(0.5f)] public float reach = 2.5f;
    [Min(0.05f)] public float cooldown = 0.6f;

    [Tooltip("Seconds from the start of the swing to the moment of the hit")]
    [Min(0f)] public float hitDelay = 0.25f;

    [Header("Animation")]
    [Tooltip("Trigger parameter in the weapon model's Animator")]
    public string attackTrigger = "Attack";

    public Sprite Icon => icon != null ? icon : item != null ? item.icon : null;
}
