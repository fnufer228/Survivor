using UnityEngine;

public class SunShafts : MonoBehaviour
{
    static readonly int DirectionId = Shader.PropertyToID("_ShaftDirection");
    static readonly int ColorId = Shader.PropertyToID("_ShaftColor");

    [SerializeField, Range(0f, 2f)] float strength = 0.55f;
    [Tooltip("Strength when the sun is low")]
    [SerializeField, Range(0f, 2f)] float lowStrength = 0.95f;

    void LateUpdate()
    {
        Light sun = RenderSettings.sun;
        DayNightManager time = DayNightManager.Instance;
        if (sun == null || time == null)
        {
            Shader.SetGlobalColor(ColorId, Color.black);
            return;
        }

        Vector3 direction = -sun.transform.forward;
        float power = time.IsDay ? Mathf.Lerp(lowStrength, strength, Mathf.InverseLerp(0.1f, 0.6f, direction.y)) : 0.12f;
        power *= Mathf.InverseLerp(-0.05f, 0.08f, direction.y);
        Shader.SetGlobalVector(DirectionId, direction);
        Shader.SetGlobalColor(ColorId, sun.color * power);
    }

    void OnDisable()
    {
        Shader.SetGlobalColor(ColorId, Color.black);
    }
}
