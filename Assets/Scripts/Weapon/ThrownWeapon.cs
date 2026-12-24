using UnityEngine;

public class ThrownWeapon : MonoBehaviour
{
    [SerializeField] LayerMask hitMask = 1;
    [SerializeField] float radius = 0.06f;
    [SerializeField] float lifeTime = 6f;
    [Tooltip("How deep the tip goes into the ground or a wall")]
    [SerializeField] float stickDepth = 0.25f;
    [Tooltip("Seconds the flying copy stays after the hit, until the pickup appears")]
    [SerializeField] float fadeDelay = 0.2f;

    Vector3 _start;
    Vector3 _velocity;
    WeaponData _weapon;
    float _dieAt;
    bool _owner;
    bool _flying;

    public void Launch(WeaponData weapon, Vector3 velocity, bool owner)
    {
        _weapon = weapon;
        _velocity = velocity;
        _owner = owner;
        _start = transform.position;
        _dieAt = Time.time + lifeTime;
        _flying = true;
        transform.rotation = Quaternion.LookRotation(velocity);
    }

    void Update()
    {
        if (Time.time >= _dieAt)
        {
            if (_flying && _owner) Loot.GiveLocal(_weapon.item, 1);
            Destroy(gameObject);
            return;
        }
        if (_flying) Step(Time.deltaTime);
    }

    void Step(float delta)
    {
        Vector3 from = transform.position;
        Vector3 move = _velocity * delta + Vector3.down * (0.5f * _weapon.throwGravity * delta * delta);
        _velocity += Vector3.down * (_weapon.throwGravity * delta);

        float length = move.magnitude;
        if (length > 0f && Physics.SphereCast(from, radius, move / length, out RaycastHit hit, length, hitMask, QueryTriggerInteraction.Ignore))
        {
            Impact(hit, from, move / length);
            return;
        }

        transform.position = from + move;
        transform.rotation = Quaternion.LookRotation(_velocity);
    }

    void Impact(RaycastHit hit, Vector3 from, Vector3 direction)
    {
        _flying = false;
        _dieAt = Time.time + fadeDelay;
        Vector3 point = from + direction * hit.distance;
        NetworkHealth victim = hit.collider.GetComponentInParent<NetworkHealth>();
        transform.position = point + direction * stickDepth;
        if (victim == null && SoundLibrary.Instance != null) Sfx.Play(SoundLibrary.Instance.stick, point);

        if (!_owner) return;

        if (victim != null)
        {
            victim.TakeProjectileHit(_weapon.throwDamage, _start);
            Vector3 flat = Vector3.ProjectOnPlane(direction, Vector3.up);
            if (flat.sqrMagnitude < 0.01f) flat = Vector3.forward;
            Drop(GroundPoint(point - flat.normalized * 0.3f) + Vector3.up * 0.05f, Quaternion.LookRotation(flat) * Quaternion.Euler(4f, Random.Range(-40f, 40f), 0f));
            return;
        }

        Drop(transform.position, transform.rotation);
    }

    void Drop(Vector3 position, Quaternion rotation)
    {
        if (DropManager.Instance != null && DropManager.Instance.RequestThrownDrop(_weapon.pickup, position, rotation)) return;
        Loot.GiveLocal(_weapon.item, 1);
    }

    Vector3 GroundPoint(Vector3 point)
    {
        int mask = hitMask & ~LayerMask.GetMask("Enemy");
        return Physics.Raycast(point + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 20f, mask, QueryTriggerInteraction.Ignore) ? hit.point : point;
    }
}