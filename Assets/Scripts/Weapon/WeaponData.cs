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

    [Header("Lunge")]
    [Tooltip("The hands stab forward")]
    public bool thrust;
    [Tooltip("Step forward during the attack, in metres")]
    [Min(0f)] public float lungeDistance;
    [Min(0f)] public float lungeDelay = 0.22f;
    [Min(0.05f)] public float lungeTime = 0.16f;

    [Header("Throw")]
    [Tooltip("Hold the right mouse button to aim, release it or press the left one to throw")]
    public bool throwable;
    [Min(1)] public int throwDamage = 40;
    [Min(1f)] public float throwSpeed = 34f;
    [Min(0f)] public float throwGravity = 7f;
    public ThrownWeapon projectile;
    [Tooltip("What lies on the ground after the throw")]
    public PickupItemType pickup;
    [Range(20f, 90f)] public float aimFov = 48f;

    public bool IsBareHands => item == null;
    public Sprite Icon => icon != null ? icon : item != null ? item.icon : null;
}
