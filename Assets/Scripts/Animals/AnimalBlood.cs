using System.Collections;
using UnityEngine;

public class AnimalBlood : MonoBehaviour
{
    [SerializeField] ParticleSystem splash;
    [Tooltip("The puddle grows under this part")]
    [SerializeField] Transform body;
    [SerializeField] GameObject puddle;
    [SerializeField] int hitDrops = 14;
    [SerializeField] int deathDrops = 30;
    [SerializeField] float puddleSize = 1f;
    [SerializeField] float puddleTime = 5f;
    [SerializeField] float puddleDelay = 0.7f;
    [Tooltip("Leaves drops behind while running with less health than this")]
    [SerializeField, Range(0f, 1f)] float bleedBelow = 0.65f;
    [SerializeField] float dropDistance = 1.6f;
    [SerializeField] float dropSize = 0.16f;
    [SerializeField] float dropLife = 14f;

    NetworkHealth _health;
    Vector3 _lastDrop;

    void Awake()
    {
        _health = GetComponent<NetworkHealth>();
        _lastDrop = transform.position;
    }

    void OnEnable()
    {
        _health.Damaged += OnDamaged;
        _health.Died += OnDied;
    }

    void OnDisable()
    {
        _health.Damaged -= OnDamaged;
        _health.Died -= OnDied;
    }

    void Update()
    {
        if (_health.IsDead || _health.Health > _health.MaxHealth * bleedBelow) return;
        if ((transform.position - _lastDrop).sqrMagnitude < dropDistance * dropDistance) return;
        _lastDrop = transform.position;
        Vector2 offset = Random.insideUnitCircle * 0.15f;
        Spill(transform.position + new Vector3(offset.x, 0f, offset.y), dropSize * Random.Range(0.6f, 1.3f), 0.25f, dropLife);
    }

    void OnDamaged()
    {
        if (splash != null) splash.Emit(hitDrops);
    }

    void OnDied()
    {
        if (splash != null) splash.Emit(deathDrops);
        StartCoroutine(SpillUnderBody());
    }

    IEnumerator SpillUnderBody()
    {
        yield return new WaitForSeconds(puddleDelay);
        Spill(body != null ? body.position : transform.position, puddleSize, puddleTime, 24f);
    }

    void Spill(Vector3 point, float size, float growTime, float life)
    {
        if (puddle == null) return;
        if (!Physics.Raycast(point + Vector3.up, Vector3.down, out RaycastHit hit, 3f, 1 << 7, QueryTriggerInteraction.Ignore)) return;

        Quaternion rotation = Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        GameObject spot = Instantiate(puddle, hit.point + hit.normal * 0.015f, rotation);
        if (!spot.TryGetComponent(out BloodPuddle blood)) blood = spot.AddComponent<BloodPuddle>();
        blood.Play(size, growTime, life);
    }
}