using Photon.Pun;
using UnityEngine;

[RequireComponent(typeof(EnemyAI))]
public class EnemyRanged : MonoBehaviourPun
{
    static readonly RaycastHit[] Hits = new RaycastHit[8];

    [Header("Projectile")]
    [SerializeField] EnemyProjectile projectile;
    [SerializeField] Transform muzzle;
    [Tooltip("Horizontal flight speed")]
    [SerializeField] float speed = 22f;
    [SerializeField] float gravity = 9f;
    [Tooltip("Random miss angle in degrees")]
    [SerializeField] float spread = 1.5f;
    [Tooltip("How much of the target movement is predicted")]
    [SerializeField, Range(0f, 1f)] float lead = 0.5f;
    [SerializeField] float aimHeight = 1f;
    [SerializeField] bool aimAtGround;
    [SerializeField] LayerMask sightMask = 1;
    [Tooltip("Buildings that the weapon must not poke through")]
    [SerializeField] LayerMask wallMask = 1 << 10;

    [Header("Keeping distance")]
    [Tooltip("Runs away from players closer than this. 0 turns it off")]
    [SerializeField] float retreatRange = 6f;
    [SerializeField] float retreatStep = 7f;
    [SerializeField] float retreatTime = 1.6f;
    [SerializeField] float retreatCooldown = 3f;

    [Header("Held projectile")]
    [SerializeField] GameObject held;
    [SerializeField] float reloadTime = 0.8f;

    public float RetreatRange => retreatRange;
    public float RetreatStep => retreatStep;
    public float RetreatTime => retreatTime;
    public float RetreatCooldown => retreatCooldown;

    Vector3 _aimStart;
    float _aimTime;
    float _showHeldAt;
    NetworkHealth _health;

    void Awake()
    {
        _health = GetComponent<NetworkHealth>();
    }

    void Update()
    {
        if (held == null) return;
        bool visible = Time.time >= _showHeldAt && !_health.IsDead;
        if (held.activeSelf != visible) held.SetActive(visible);
    }

    Vector3 Origin => muzzle != null ? muzzle.position : transform.position + Vector3.up * aimHeight;

    Vector3 ShotOrigin()
    {
        Vector3 origin = Origin;
        Vector3 body = transform.position;
        body.y = origin.y;
        Vector3 reach = origin - body;
        float length = reach.magnitude;
        if (length < 0.01f) return origin;
        return Physics.Raycast(body, reach / length, length + 0.25f, wallMask, QueryTriggerInteraction.Ignore) ? body : origin;
    }

    Vector3 AimPoint(NetworkHealth target)
    {
        GoldenBoulder boulder = GoldenBoulder.Instance;
        if (boulder != null && target == boulder.Health) return boulder.AimPoint;
        return target.transform.position + Vector3.up * (aimAtGround ? 0.1f : aimHeight);
    }

    public bool HasSight(NetworkHealth target) => HasSightFrom(transform.position, target);

    public bool HasSightFrom(Vector3 place, NetworkHealth target)
    {
        Vector3 from = place + Vector3.up * aimHeight * transform.localScale.y;
        Vector3 to = AimPoint(target) + (aimAtGround ? Vector3.up : Vector3.zero);
        Vector3 delta = to - from;
        int count = Physics.RaycastNonAlloc(from, delta.normalized, Hits, delta.magnitude, sightMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (Hits[i].collider.GetComponentInParent<NetworkHealth>() == null) return false;
        return true;
    }

    public void Aim(NetworkHealth target)
    {
        _aimStart = target.transform.position;
        _aimTime = Time.time;
    }

    public void Fire(NetworkHealth target, int damage)
    {
        Vector3 origin = ShotOrigin();
        Vector3 point = AimPoint(target);
        float aimed = Time.time - _aimTime;
        Vector3 drift = aimed > 0.05f ? (target.transform.position - _aimStart) / aimed : Vector3.zero;
        drift.y = 0f;
        drift = Vector3.ClampMagnitude(drift, 8f);

        Vector3 flat = point - origin;
        flat.y = 0f;
        float time = Mathf.Max(0.15f, flat.magnitude / speed);
        FireAt(point + drift * (lead * time), damage);
    }

    public void FireAt(Vector3 point, int damage)
    {
        Vector3 origin = ShotOrigin();
        Vector3 flat = point - origin;
        flat.y = 0f;
        float time = Mathf.Max(0.15f, flat.magnitude / speed);

        Vector3 velocity = Velocity(origin, point, time, gravity);
        velocity = Quaternion.Euler(Random.Range(-spread, spread), Random.Range(-spread, spread), 0f) * velocity;
        photonView.RPC(nameof(RPC_Shoot), RpcTarget.All, origin, velocity, damage);
    }

    public static Vector3 Velocity(Vector3 origin, Vector3 point, float time, float gravity)
    {
        return (point - origin) / time + Vector3.up * (0.5f * gravity * time);
    }

    [PunRPC]
    void RPC_Shoot(Vector3 origin, Vector3 velocity, int damage)
    {
        _showHeldAt = Time.time + reloadTime;
        if (projectile == null) return;
        EnemyProjectile shot = Instantiate(projectile, origin, Quaternion.LookRotation(velocity));
        shot.Launch(velocity, gravity, damage);
    }
}
