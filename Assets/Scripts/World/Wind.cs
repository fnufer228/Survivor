using UnityEngine;

public class Wind : MonoBehaviour
{
    static readonly int WindId = Shader.PropertyToID("_SurvivorWind");

    [Tooltip("Wind strength near the sea level")]
    [SerializeField, Range(0f, 1f)] float calm = 0.28f;
    [Tooltip("Wind strength on the mountain tops")]
    [SerializeField, Range(0f, 2f)] float storm = 1.25f;
    [Tooltip("Heights between which the wind grows")]
    [SerializeField] Vector2 heights = new Vector2(6f, 95f);
    [SerializeField, Range(0f, 1f)] float gusts = 0.45f;

    float _phase;
    static float _blowStart;
    static float _blowTime;

    public static float Strength { get; private set; }
    public static float Altitude { get; private set; }
    public static Vector3 Direction { get; private set; } = Vector3.right;

    public static void Blow(float seconds)
    {
        _blowStart = Time.time;
        _blowTime = seconds;
    }

    static float Blowing()
    {
        float passed = _blowTime > 0f ? (Time.time - _blowStart) / _blowTime : 1f;
        return passed >= 0f && passed < 1f ? Mathf.Pow(Mathf.Sin(passed * Mathf.PI), 1.5f) : 0f;
    }

    void Update()
    {
        float height = Sfx.TryGetEars(out Vector3 ears) ? ears.y : 0f;
        Altitude = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(heights.x, heights.y, height));

        float gust = Mathf.PerlinNoise(Time.time * 0.13f, 3.7f) * 0.7f + Mathf.PerlinNoise(Time.time * 0.45f, 8.1f) * 0.3f;
        Strength = Mathf.Lerp(calm, storm, Altitude) * Mathf.Lerp(1f - gusts, 1f + gusts, gust) + Blowing() * 0.45f;

        float angle = 35f + (Mathf.PerlinNoise(Time.time * 0.02f, 21f) - 0.5f) * 120f;
        Direction = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;

        _phase = Mathf.Repeat(_phase + Time.deltaTime * (0.8f + Strength * 1.4f), 1000f);
        Shader.SetGlobalVector(WindId, new Vector4(Direction.x * Strength, Direction.z * Strength, _phase, Strength));
    }

    void OnDisable()
    {
        Shader.SetGlobalVector(WindId, Vector4.zero);
    }
}
