using UnityEngine;

[RequireComponent(typeof(EnemyAI))]
public class EnemyShield : MonoBehaviour
{
    static readonly int AttackState = Animator.StringToHash("Attack");
    static readonly int DeathState = Animator.StringToHash("Death");

    [Tooltip("Hits from inside this angle in front of the enemy are blocked")]
    [SerializeField, Range(0f, 360f)] float blockAngle = 140f;
    [Tooltip("Part of the damage that still goes through the shield")]
    [SerializeField, Range(0f, 1f)] float damageThrough = 0.15f;
    [SerializeField] Transform shield;
    [SerializeField] float shakeAngle = 12f;
    [SerializeField] float shakeTime = 0.25f;
    [Tooltip("Animator layer that keeps the shield raised")]
    [SerializeField] int guardLayer = 1;
    [SerializeField] float guardSpeed = 6f;

    EnemyAI _ai;
    NetworkHealth _health;
    Quaternion _rest;
    float _shakeUntil;
    float _guard = 1f;

    void Awake()
    {
        _ai = GetComponent<EnemyAI>();
        _health = GetComponent<NetworkHealth>();
        if (shield != null) _rest = shield.localRotation;
    }

    void OnEnable()
    {
        _health.HitFilter = Filter;
        _health.Blocked += OnBlocked;
    }

    void OnDisable()
    {
        _health.HitFilter = null;
        _health.Blocked -= OnBlocked;
    }

    public int Filter(int damage, Vector3 attacker)
    {
        if (_ai.IsAttacking) return damage;

        Vector3 delta = attacker - transform.position;
        delta.y = 0f;
        if (delta.sqrMagnitude < 0.01f || Vector3.Angle(transform.forward, delta) > blockAngle * 0.5f) return damage;
        return Mathf.Max(1, Mathf.RoundToInt(damage * damageThrough));
    }

    void OnBlocked() => _shakeUntil = Time.time + shakeTime;

    void Update()
    {
        Animator animator = _ai.Animator;
        if (animator == null || guardLayer >= animator.layerCount) return;

        int state = animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
        float target = state == AttackState || state == DeathState ? 0f : 1f;
        _guard = Mathf.MoveTowards(_guard, target, guardSpeed * Time.deltaTime);
        animator.SetLayerWeight(guardLayer, _guard);
    }

    void LateUpdate()
    {
        if (shield == null) return;
        float left = _shakeUntil - Time.time;
        if (left <= 0f)
        {
            shield.localRotation = _rest;
            return;
        }
        float amount = left / shakeTime;
        shield.localRotation = _rest * Quaternion.Euler(Mathf.Sin(left * 60f) * shakeAngle * amount, 0f, 0f);
    }
}
