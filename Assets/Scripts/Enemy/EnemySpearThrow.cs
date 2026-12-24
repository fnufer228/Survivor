using System.Collections;
using Photon.Pun;
using UnityEngine;

[RequireComponent(typeof(EnemyAI))]
public class EnemySpearThrow : MonoBehaviourPun
{
    static readonly int AimHash = Animator.StringToHash("Aim");
    static readonly int ThrowHash = Animator.StringToHash("Throw");

    [SerializeField] EnemyProjectile projectile;
    [Tooltip("Spear in the hand. Hidden until a new one is taken")]
    [SerializeField] GameObject held;
    [SerializeField] Vector2 range = new Vector2(5.5f, 14f);
    [SerializeField] Vector2 cooldown = new Vector2(7f, 13f);
    [SerializeField, Range(0f, 1f)] float chance = 0.65f;
    [Tooltip("Seconds of aiming, so the player can step aside")]
    [SerializeField] float aimTime = 0.75f;
    [SerializeField] float releaseDelay = 0.2f;
    [SerializeField] float recoverTime = 0.35f;
    [Tooltip("Seconds until it takes the next spear")]
    [SerializeField] float rearmTime = 1.8f;
    [SerializeField] float speed = 17f;
    [SerializeField] float gravity = 9f;
    [SerializeField] float spread = 1.6f;
    [SerializeField, Range(0f, 1f)] float lead = 0.55f;
    [SerializeField] Vector3 releaseOffset = new Vector3(0.25f, 1.35f, 0.35f);
    [SerializeField] LayerMask blockers = 1 | 1 << 6 | 1 << 7 | 1 << 10;

    EnemyAI _ai;
    float _next;

    void Awake()
    {
        _ai = GetComponent<EnemyAI>();
        _next = Time.time + Random.Range(1f, 4f);
    }

    public bool TryThrow(NetworkHealth target, float distance, int damage)
    {
        if (projectile == null || Time.time < _next || distance < range.x || distance > range.y) return false;
        if (Physics.Linecast(Origin, Middle(target), blockers, QueryTriggerInteraction.Ignore)) return false;

        if (Random.value > chance)
        {
            _next = Time.time + Random.Range(1.5f, 3f);
            return false;
        }

        _next = Time.time + Random.Range(cooldown.x, cooldown.y);
        _ai.Hold(aimTime + releaseDelay + recoverTime);
        photonView.RPC(nameof(RPC_AimSpear), RpcTarget.All);
        StartCoroutine(ThrowAt(target, damage));
        return true;
    }

    Vector3 Origin => transform.TransformPoint(releaseOffset);

    static Vector3 Middle(NetworkHealth target) => target.transform.position + Vector3.up;

    IEnumerator ThrowAt(NetworkHealth target, int damage)
    {
        yield return new WaitForSeconds(aimTime);
        Vector3 before = target != null ? target.transform.position : Vector3.zero;
        yield return new WaitForSeconds(releaseDelay);
        if (target == null || _ai.Health.IsDead) yield break;

        Vector3 origin = Origin;
        Vector3 point = Middle(target);
        Vector3 drift = Vector3.ClampMagnitude((target.transform.position - before) / releaseDelay, 8f);
        drift.y = 0f;
        Vector3 flat = point - origin;
        flat.y = 0f;
        float time = Mathf.Max(0.15f, flat.magnitude / speed);
        Vector3 velocity = EnemyRanged.Velocity(origin, point + drift * (time * lead), time, gravity);
        velocity = Quaternion.Euler(Random.Range(-spread, spread), Random.Range(-spread, spread), 0f) * velocity;
        photonView.RPC(nameof(RPC_ThrowSpear), RpcTarget.All, origin, velocity, damage);
    }

    [PunRPC]
    void RPC_AimSpear()
    {
        StartCoroutine(Swing());
    }

    IEnumerator Swing()
    {
        Animator animator = _ai.Animator;
        if (animator == null) yield break;
        animator.SetBool(AimHash, true);
        yield return new WaitForSeconds(aimTime);
        animator.SetBool(AimHash, false);
        if (!_ai.Health.IsDead) animator.SetTrigger(ThrowHash);
    }

    [PunRPC]
    void RPC_ThrowSpear(Vector3 origin, Vector3 velocity, int damage)
    {
        Instantiate(projectile, origin, Quaternion.LookRotation(velocity)).Launch(velocity, gravity, damage);
        StartCoroutine(Rearm());
    }

    IEnumerator Rearm()
    {
        if (held == null) yield break;
        _ai.DelayAttack(rearmTime);
        held.SetActive(false);
        yield return new WaitForSeconds(rearmTime);
        held.SetActive(true);
    }

    void Throw()
    {
    }
}