using UnityEngine;

public class EnemyProjectile : MonoBehaviour
{
    [SerializeField] LayerMask hitMask = 1;
    [SerializeField] float radius = 0.1f;
    [SerializeField] float lifeTime = 6f;
    [Tooltip("Seconds the projectile stays stuck in the ground or a wall")]
    [SerializeField] float stickTime = 6f;
    [SerializeField] float stickDepth = 0.15f;
    [Tooltip("Degrees per second. 0 keeps the nose along the flight path")]
    [SerializeField] float spin = 0f;

    [Header("Explosion")]
    [Tooltip("0 means only a direct hit deals damage")]
    [SerializeField, Min(0f)] float blastRadius = 0f;
    [SerializeField] EnemyFirePatch firePatch;

    Vector3 _velocity;
    float _gravity;
    int _damage;
    float _dieAt;
    bool _flying;

    public void Launch(Vector3 velocity, float gravity, int damage)
    {
        _velocity = velocity;
        _gravity = gravity;
        _damage = damage;
        _dieAt = Time.time + lifeTime;
        _flying = true;
        if (SoundLibrary.Instance != null) Sfx.Play(SoundLibrary.Instance.swing, transform.position, 0.8f, 1.3f);
    }

    void Update()
    {
        if (Time.time >= _dieAt)
        {
            Destroy(gameObject);
            return;
        }
        if (_flying) Step(Time.deltaTime);
    }

    void Step(float delta)
    {
        Vector3 from = transform.position;
        Vector3 move = _velocity * delta + Vector3.down * (0.5f * _gravity * delta * delta);
        _velocity += Vector3.down * (_gravity * delta);

        float length = move.magnitude;
        if (length > 0f && Physics.SphereCast(from, radius, move / length, out RaycastHit hit, length, hitMask, QueryTriggerInteraction.Ignore))
        {
            Impact(hit, from, move / length);
            return;
        }

        transform.position = from + move;
        if (spin > 0f) transform.Rotate(spin * delta, 0f, 0f, Space.Self);
        else if (_velocity.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(_velocity);
    }

    void Impact(RaycastHit hit, Vector3 from, Vector3 direction)
    {
        _flying = false;
        Vector3 point = from + direction * hit.distance;
        NetworkHealth victim = hit.collider.GetComponentInParent<NetworkHealth>();
        BuildingHealth building = hit.collider.GetComponentInParent<BuildingHealth>();
        if (building != null) building.TakeLocalHit(_damage);

        if (blastRadius > 0f)
        {
            Blast(point, victim);
            if (firePatch != null) Instantiate(firePatch, GroundPoint(point), Quaternion.identity);
            Destroy(gameObject);
            return;
        }

        if (victim != null) victim.TakeLocalHit(_damage);

        if (victim != null && PlayerDeath.Players.Contains(victim))
        {
            Destroy(gameObject);
            return;
        }

        transform.position = point + direction * stickDepth;
        if (SoundLibrary.Instance != null) Sfx.Play(SoundLibrary.Instance.stick, point, 0.8f, 1.2f);
        _dieAt = Time.time + stickTime;
    }

    void Blast(Vector3 point, NetworkHealth direct)
    {
        foreach (NetworkHealth player in PlayerDeath.Players)
        {
            if (player == null || player == direct) continue;
            Vector3 delta = player.transform.position + Vector3.up - point;
            float distance = delta.magnitude;
            if (distance > blastRadius) continue;
            float falloff = Mathf.Lerp(1f, 0.4f, distance / blastRadius);
            player.TakeLocalHit(Mathf.Max(1, Mathf.RoundToInt(_damage * falloff)));
        }

        if (direct != null) direct.TakeLocalHit(_damage);
    }

    Vector3 GroundPoint(Vector3 point)
    {
        return Physics.Raycast(point + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 6f, hitMask, QueryTriggerInteraction.Ignore)
            ? hit.point
            : point;
    }
}
