using UnityEngine;

public class PlayerStamina : MonoBehaviour
{
    [SerializeField, Min(1f)] float max = 100f;
    [Tooltip("Spent per second of sprinting")]
    [SerializeField, Min(0f)] float sprintCost = 14f;
    [Tooltip("Restored per second of rest")]
    [SerializeField, Min(0f)] float recovery = 20f;
    [Tooltip("Seconds without sprinting before it starts to restore")]
    [SerializeField, Min(0f)] float recoveryDelay = 0.8f;
    [Tooltip("After running out, sprinting works again from this share")]
    [SerializeField, Range(0f, 1f)] float exhaustedUntil = 0.25f;

    NetworkHealth _health;
    float _value;
    float _recoverAt;

    public float Ratio => _value / max;
    public bool IsExhausted { get; private set; }

    void Awake()
    {
        _value = max;
        _health = GetComponent<NetworkHealth>();
    }

    void OnEnable()
    {
        if (_health != null) _health.Revived += Restore;
    }

    void OnDisable()
    {
        if (_health != null) _health.Revived -= Restore;
    }

    public bool Tick(bool wantsSprint)
    {
        if (wantsSprint && !IsExhausted)
        {
            _value = Mathf.Max(0f, _value - sprintCost * Time.deltaTime);
            _recoverAt = Time.time + recoveryDelay;
            if (_value <= 0f) IsExhausted = true;
            return !IsExhausted;
        }

        if (Time.time >= _recoverAt) _value = Mathf.Min(max, _value + recovery * Time.deltaTime);
        if (IsExhausted && Ratio >= exhaustedUntil) IsExhausted = false;
        return false;
    }

    void Restore()
    {
        _value = max;
        IsExhausted = false;
    }
}