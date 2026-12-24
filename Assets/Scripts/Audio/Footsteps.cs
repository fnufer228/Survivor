using UnityEngine;

public class Footsteps : MonoBehaviour
{
    [SerializeField, Range(0f, 2f)] float loudness = 1f;
    [SerializeField] float pitch = 1f;
    [Tooltip("Metres between two steps while walking slowly and while running")]
    [SerializeField] Vector2 stride = new Vector2(1.05f, 2.35f);
    [Tooltip("Speed that counts as running")]
    [SerializeField] float runSpeed = 8f;
    [Tooltip("How far above the ground the feet can be")]
    [SerializeField] float reach = 0.35f;

    PlayerMovement _player;
    NetworkHealth _health;
    Vector3 _last;
    float _way;
    float _speed;
    float _airTime;
    float _fall;
    float _nextLook;
    float _bushDepth;
    bool _inBush;

    void Awake()
    {
        _player = GetComponent<PlayerMovement>();
        _health = GetComponent<NetworkHealth>();
    }

    void OnEnable() => _last = transform.position;

    void Update()
    {
        Vector3 position = transform.position;
        Vector3 move = position - _last;
        _last = position;
        if (Time.deltaTime <= 0f || _health != null && _health.IsDead) return;
        if (move.sqrMagnitude > 9f) return;

        float drop = -move.y / Time.deltaTime;
        move.y = 0f;
        float length = move.magnitude;
        _speed = Mathf.Lerp(_speed, length / Time.deltaTime, 1f - Mathf.Exp(-12f * Time.deltaTime));

        if (_airTime > 0f || length > 0.0001f)
        {
            bool grounded = SurfaceProbe.TryGet(position, reach, out Surface surface);
            if (!grounded)
            {
                _airTime += Time.deltaTime;
                _fall = Mathf.Max(_fall, drop);
                return;
            }
            if (_airTime > 0.18f)
            {
                Step(position, surface, Mathf.Lerp(0.8f, 1.5f, _fall / 12f), 0.9f);
                if (surface == Surface.Water && _fall > 4f) Sfx.Play(SoundLibrary.Instance.splash, position, Mathf.Clamp01(_fall / 10f));
                _way = 0f;
            }
            _airTime = 0f;
            _fall = 0f;

            _way += length;
            if (_speed < 0.4f) return;

            bool entered = LookForBush(position);
            float next = Mathf.Lerp(stride.x, stride.y, _speed / runSpeed);
            if (_inBush) next = Mathf.Min(next, stride.x) * 0.7f;
            if (!entered && _way < next) return;
            _way = 0f;

            float effort = Mathf.Clamp01(_speed / runSpeed);
            float volume = Mathf.Lerp(0.35f, 1f, effort * effort);
            if (_player != null && _player.IsCrouching) volume *= 0.35f;
            Step(position, surface, volume, Mathf.Lerp(0.95f, 1.08f, effort));
        }
    }

    bool LookForBush(Vector3 position)
    {
        if (Time.time < _nextLook) return false;
        _nextLook = Time.time + 0.08f;
        bool before = _inBush;
        _inBush = BushField.Inside(position, out _bushDepth) != null;
        return _inBush && !before;
    }

    void Step(Vector3 position, Surface surface, float volume, float speedPitch)
    {
        SoundLibrary library = SoundLibrary.Instance;
        if (library == null) return;

        float tone = pitch * speedPitch;
        if (_inBush && surface != Surface.Water)
        {
            Sfx.Play(library.Steps(Surface.Bush), position + Vector3.up * 0.4f, volume * loudness * Mathf.Lerp(0.7f, 1.15f, _bushDepth * 2f), tone);
            volume *= 0.45f;
        }
        Sfx.Play(library.Steps(surface), position, volume * loudness, tone);
    }
}