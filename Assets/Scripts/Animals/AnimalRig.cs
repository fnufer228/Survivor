using UnityEngine;

public class AnimalRig : MonoBehaviour
{
    [System.Serializable]
    public class Leg
    {
        public Transform upper;
        public Transform lower;
        [Tooltip("Part of the step cycle the leg starts at when walking")]
        [Range(0f, 1f)] public float walkPhase;
        [Range(0f, 1f)] public float runPhase;
        public bool front;
    }

    [Header("Parts")]
    [SerializeField] Transform model;
    [SerializeField] Transform body;
    [SerializeField] Transform neck;
    [SerializeField] Transform head;
    [SerializeField] Transform tail;
    [SerializeField] Leg[] legs;

    [Header("Gait")]
    [Tooltip("Metres covered by one full step cycle")]
    [SerializeField] float walkStride = 1.3f;
    [SerializeField] float runStride = 4.2f;
    [SerializeField] float runFrom = 4f;
    [SerializeField] float walkSwing = 24f;
    [SerializeField] float runSwing = 46f;
    [SerializeField] float kneeBend = 55f;
    [SerializeField] float hopHeight = 0.18f;
    [SerializeField] float bodyRock = 7f;

    [Header("Idle")]
    [SerializeField] float grazeNeck = 62f;
    [SerializeField] float grazeHead = 18f;
    [SerializeField] float breath = 0.012f;
    [SerializeField] float tailSwing = 14f;
    [SerializeField] float maxLook = 60f;

    [Header("Death")]
    [SerializeField] float fallTime = 0.75f;
    [Tooltip("Half of the body width, so the lying body rests on the ground")]
    [SerializeField] float bodyHalfWidth = 0.18f;
    [SerializeField] float sinkAfter = 16f;
    [SerializeField] float sinkTime = 3f;
    [SerializeField] float sinkDepth = 0.8f;

    Animal _animal;
    NetworkHealth _health;
    Pose _bodyRest, _neckRest, _headRest, _tailRest;
    Quaternion[] _upperRest, _lowerRest;
    Vector3 _modelRest;
    Vector3 _lastPosition;
    Vector3 _normal = Vector3.up;
    float _speed;
    float _phase;
    float _graze;
    float _lookYaw;
    float _seed;
    float _hit;
    float _fallSide = 1f;
    float _diedAt = -1f;
    float _nextNormal;

    void Awake()
    {
        _animal = GetComponent<Animal>();
        _health = GetComponent<NetworkHealth>();
        _seed = Random.Range(0f, 100f);
        _modelRest = model.localPosition;
        _bodyRest = Rest(body);
        _neckRest = Rest(neck);
        _headRest = Rest(head);
        _tailRest = Rest(tail);
        _upperRest = new Quaternion[legs.Length];
        _lowerRest = new Quaternion[legs.Length];
        for (int i = 0; i < legs.Length; i++)
        {
            _upperRest[i] = legs[i].upper.localRotation;
            if (legs[i].lower != null) _lowerRest[i] = legs[i].lower.localRotation;
        }
        _lastPosition = transform.position;
    }

    static Pose Rest(Transform part) => part != null ? new Pose(part.localPosition, part.localRotation) : Pose.identity;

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

    void OnDamaged() => _hit = 1f;

    void OnDied()
    {
        _diedAt = Time.time;
        _fallSide = FallSide();
    }

    float FallSide() => (_animal.photonView.ViewID & 1) == 0 ? 1f : -1f;

    void LateUpdate()
    {
        float delta = Time.deltaTime;
        if (delta <= 0f) return;

        Vector3 move = transform.position - _lastPosition;
        move.y = 0f;
        _lastPosition = transform.position;
        _speed = Mathf.Lerp(_speed, _diedAt < 0f ? Mathf.Min(move.magnitude / delta, 14f) : 0f, 1f - Mathf.Exp(-9f * delta));
        _hit = Mathf.MoveTowards(_hit, 0f, delta * 4f);

        AlignToGround(delta);
        if (_diedAt >= 0f) Lie(Time.time - _diedAt);
        else Live(delta);
    }

    void AlignToGround(float delta)
    {
        if (Time.time >= _nextNormal)
        {
            _nextNormal = Time.time + 0.15f;
            if (Physics.Raycast(transform.position + Vector3.up, Vector3.down, out RaycastHit hit, 3f, 1 << 7, QueryTriggerInteraction.Ignore)) _normal = hit.normal;
        }
        Quaternion target = Quaternion.Inverse(transform.rotation) * Quaternion.FromToRotation(Vector3.up, _normal) * transform.rotation;
        if (_diedAt < 0f) model.localRotation = Quaternion.Slerp(model.localRotation, target, 1f - Mathf.Exp(-6f * delta));
    }

    void Live(float delta)
    {
        float run = Mathf.InverseLerp(runFrom * 0.6f, runFrom * 1.3f, _speed);
        float moving = Mathf.Clamp01(_speed / 0.5f);
        float stride = Mathf.Lerp(walkStride, runStride, run);
        _phase = Mathf.Repeat(_phase + _speed / stride * delta, 1f);

        float swing = Mathf.Lerp(walkSwing, runSwing, run) * moving;
        for (int i = 0; i < legs.Length; i++)
        {
            Leg leg = legs[i];
            float angle = (_phase + Mathf.Lerp(leg.walkPhase, leg.runPhase, run)) * Mathf.PI * 2f;
            legs[i].upper.localRotation = _upperRest[i] * Quaternion.Euler(-Mathf.Sin(angle) * swing, 0f, 0f);
            if (leg.lower == null) continue;
            float lift = Mathf.Max(0f, Mathf.Cos(angle)) * kneeBend * moving * Mathf.Lerp(0.6f, 1f, run);
            leg.lower.localRotation = _lowerRest[i] * Quaternion.Euler(leg.front ? lift : lift * 0.8f, 0f, 0f);
        }

        float cycle = _phase * Mathf.PI * 2f;
        float hop = Mathf.Max(0f, Mathf.Sin(cycle)) * hopHeight * run + Mathf.Abs(Mathf.Sin(cycle * 2f)) * hopHeight * 0.12f * moving * (1f - run);
        float breathing = Mathf.Sin(Time.time * 1.9f + _seed) * breath;
        body.localPosition = _bodyRest.position + Vector3.up * (hop + breathing);
        body.localRotation = _bodyRest.rotation * Quaternion.Euler(Mathf.Cos(cycle) * bodyRock * run - _hit * 9f, 0f, _hit * 7f * _fallSide);

        bool watching = _animal.Watched != null;
        bool grazing = !watching && _speed < 0.25f && Mathf.PerlinNoise(_seed, Time.time * 0.13f) > 0.42f;
        _graze = Mathf.MoveTowards(_graze, grazing ? 1f : 0f, delta * (watching ? 3.5f : 0.9f));
        float bend = Mathf.SmoothStep(0f, 1f, _graze);

        float yaw = 0f;
        if (watching)
        {
            Vector3 to = transform.InverseTransformPoint(_animal.Watched.position);
            yaw = Mathf.Clamp(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -maxLook, maxLook);
        }
        else if (_speed < 0.25f)
        {
            yaw = (Mathf.PerlinNoise(_seed + 7f, Time.time * 0.2f) - 0.5f) * 70f * (1f - bend);
        }
        if (run > 0.5f) yaw = 0f;
        _lookYaw = Mathf.Lerp(_lookYaw, yaw, 1f - Mathf.Exp(-6f * delta));

        float chew = Mathf.Sin(Time.time * 7f + _seed) * 3f * bend;
        float nod = Mathf.Sin(cycle * 2f) * 4f * moving + 14f * run;
        if (neck != null)
        {
            neck.localRotation = Quaternion.Euler(0f, _lookYaw * 0.45f, 0f) * _neckRest.rotation * Quaternion.Euler(bend * grazeNeck + nod, 0f, 0f);
            head.localRotation = Quaternion.Euler(0f, _lookYaw * 0.55f, 0f) * _headRest.rotation * Quaternion.Euler(bend * grazeHead + chew - nod * 0.6f, 0f, 0f);
        }
        else
        {
            head.localRotation = Quaternion.Euler(0f, _lookYaw * 0.7f, 0f) * _headRest.rotation * Quaternion.Euler(bend * grazeHead + chew + nod * 0.3f, 0f, 0f);
        }

        if (tail != null)
        {
            float wag = Mathf.Sin(Time.time * (3f + run * 6f) + _seed) * tailSwing * (0.35f + 0.65f * Mathf.PerlinNoise(_seed + 3f, Time.time * 0.6f));
            tail.localRotation = _tailRest.rotation * Quaternion.Euler(-22f * run, wag, 0f);
        }
    }

    void Lie(float time)
    {
        float t = Mathf.Clamp01(time / fallTime);
        float fall = t * t * (3f - 2f * t);
        float bounce = time > fallTime ? Mathf.Exp(-(time - fallTime) * 7f) * Mathf.Sin((time - fallTime) * 18f) * 5f : 0f;
        float kneel = Mathf.Sin(Mathf.Clamp01(time / (fallTime * 0.8f)) * Mathf.PI);
        float sink = Mathf.Clamp01((time - sinkAfter) / sinkTime) * sinkDepth;

        Quaternion ground = Quaternion.Inverse(transform.rotation) * Quaternion.FromToRotation(Vector3.up, _normal) * transform.rotation;
        model.localRotation = ground * Quaternion.Euler(0f, 0f, _fallSide * (fall * 88f - Mathf.Abs(bounce)));
        model.localPosition = _modelRest + Vector3.up * (bodyHalfWidth * fall - sink);

        body.localPosition = _bodyRest.position + Vector3.down * (kneel * hopHeight * 0.8f);
        body.localRotation = Quaternion.Slerp(body.localRotation, _bodyRest.rotation, t);

        float twitch = Mathf.Exp(-time * 1.6f) * Mathf.Sin(time * 21f) * 9f;
        for (int i = 0; i < legs.Length; i++)
        {
            float side = legs[i].front ? -1f : 1f;
            float relaxed = side * (16f + i * 5f) + kneel * side * 24f + twitch;
            legs[i].upper.localRotation = Quaternion.Slerp(legs[i].upper.localRotation, _upperRest[i] * Quaternion.Euler(relaxed, 0f, 0f), 1f - Mathf.Exp(-10f * Time.deltaTime));
            if (legs[i].lower != null)
                legs[i].lower.localRotation = Quaternion.Slerp(legs[i].lower.localRotation, _lowerRest[i] * Quaternion.Euler(kneel * 70f + 18f + i * 4f, 0f, 0f), 1f - Mathf.Exp(-10f * Time.deltaTime));
        }

        if (neck != null)
        {
            neck.localRotation = Quaternion.Slerp(neck.localRotation, _neckRest.rotation * Quaternion.Euler(38f, 0f, _fallSide * 10f), 1f - Mathf.Exp(-5f * Time.deltaTime));
            head.localRotation = Quaternion.Slerp(head.localRotation, _headRest.rotation * Quaternion.Euler(-12f, 0f, _fallSide * 8f), 1f - Mathf.Exp(-5f * Time.deltaTime));
        }
        else
        {
            head.localRotation = Quaternion.Slerp(head.localRotation, _headRest.rotation * Quaternion.Euler(12f, 0f, 0f), 1f - Mathf.Exp(-5f * Time.deltaTime));
        }
    }
}