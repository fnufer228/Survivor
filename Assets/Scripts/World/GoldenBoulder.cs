using UnityEngine;

[RequireComponent(typeof(NetworkHealth))]
public class GoldenBoulder : MonoBehaviour
{
    public static GoldenBoulder Instance { get; private set; }

    [SerializeField] Transform visual;
    [SerializeField] float shakeStrength = 0.08f;
    [SerializeField] float shakeTime = 0.2f;

    public NetworkHealth Health { get; private set; }
    public bool IsAlive => Health != null && !Health.IsDead;
    public Vector3 Position { get; private set; }
    public float Radius { get; private set; }
    public Vector3 AimPoint { get; private set; }

    Vector3 _visualRest;
    float _shakeUntil;

    void Awake()
    {
        Instance = this;
        Health = GetComponent<NetworkHealth>();
        if (visual == null && transform.childCount > 0) visual = transform.GetChild(0);
        if (visual != null) _visualRest = visual.localPosition;
        MeasureBounds();
    }

    void OnEnable() => Health.Damaged += OnDamaged;

    void OnDisable() => Health.Damaged -= OnDamaged;

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void MeasureBounds()
    {
        Position = transform.position;
        Radius = 1f;
        AimPoint = transform.position + Vector3.up;

        Collider[] colliders = GetComponentsInChildren<Collider>();
        if (colliders.Length == 0) return;

        Bounds bounds = colliders[0].bounds;
        for (int i = 1; i < colliders.Length; i++) bounds.Encapsulate(colliders[i].bounds);

        Position = new Vector3(bounds.center.x, transform.position.y, bounds.center.z);
        Radius = (bounds.extents.x + bounds.extents.z) * 0.5f;
        AimPoint = bounds.center;
    }

    public float SurfaceDistance(Vector3 point)
    {
        Vector3 delta = point - Position;
        delta.y = 0f;
        return Mathf.Max(0f, delta.magnitude - Radius);
    }

    void Update()
    {
        if (visual == null) return;

        if (Time.time < _shakeUntil)
        {
            Vector2 offset = Random.insideUnitCircle * shakeStrength;
            visual.localPosition = _visualRest + new Vector3(offset.x, 0f, offset.y);
        }
        else if (visual.localPosition != _visualRest)
        {
            visual.localPosition = _visualRest;
        }
    }

    void OnDamaged() => _shakeUntil = Time.time + shakeTime;
}
