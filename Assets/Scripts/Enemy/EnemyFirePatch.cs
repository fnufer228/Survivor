using UnityEngine;

public class EnemyFirePatch : MonoBehaviour
{
    [SerializeField] float radius = 1.8f;
    [SerializeField] float duration = 4f;
    [SerializeField] int damagePerTick = 3;
    [SerializeField] float tick = 0.5f;
    [SerializeField] float height = 1.5f;
    [SerializeField] Transform visual;
    [SerializeField] Light fireLight;

    float _start;
    float _nextTick;
    Vector3 _scale = Vector3.one;
    float _light;

    void Awake()
    {
        _start = Time.time;
        _nextTick = Time.time + tick;
        if (visual != null) _scale = visual.localScale;
        if (fireLight != null) _light = fireLight.intensity;
    }

    void Update()
    {
        float age = Time.time - _start;
        if (age >= duration)
        {
            Destroy(gameObject);
            return;
        }

        float grow = Mathf.Clamp01(age / 0.15f) * Mathf.Clamp01((duration - age) / 0.8f);
        if (visual != null) visual.localScale = _scale * Mathf.Max(0.01f, grow);
        if (fireLight != null) fireLight.intensity = _light * grow * (0.8f + Mathf.PerlinNoise(Time.time * 8f, _start) * 0.4f);

        if (Time.time < _nextTick) return;
        _nextTick = Time.time + tick;

        foreach (NetworkHealth player in PlayerDeath.Players)
        {
            if (player == null) continue;
            Vector3 delta = player.transform.position - transform.position;
            if (Mathf.Abs(delta.y) > height) continue;
            delta.y = 0f;
            if (delta.sqrMagnitude <= radius * radius) player.TakeLocalHit(damagePerTick);
        }
    }
}
