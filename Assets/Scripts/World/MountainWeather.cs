using UnityEngine;

public class MountainWeather : MonoBehaviour
{
    [SerializeField] ParticleSystem snow;
    [SerializeField] ParticleSystem leaves;
    [Tooltip("Snow starts at the first height and is the thickest at the second one")]
    [SerializeField] Vector2 snowHeights = new Vector2(62f, 110f);
    [SerializeField] float snowRate = 420f;
    [SerializeField] float leavesRate = 5f;
    [SerializeField] float windSpeed = 9f;

    void LateUpdate()
    {
        Camera view = Camera.main;
        if (view == null) return;

        Vector3 eye = view.transform.position;
        Vector3 blow = Wind.Direction * (Wind.Strength * windSpeed);
        transform.position = eye;

        float cold = Mathf.InverseLerp(snowHeights.x, snowHeights.y, eye.y);
        Blow(snow, cold * snowRate, blow, 1.4f);
        Blow(leaves, (1f - cold) * leavesRate * Mathf.Clamp01(Wind.Strength * 1.6f), blow * 0.55f, 0.9f);
    }

    static void Blow(ParticleSystem system, float rate, Vector3 wind, float fall)
    {
        if (system == null) return;
        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = rate;
        ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
        velocity.x = wind.x;
        velocity.y = -fall;
        velocity.z = wind.z;
        ParticleSystem.ShapeModule shape = system.shape;
        shape.position = new Vector3(-wind.x * 1.2f, 6f, -wind.z * 1.2f);
    }
}
