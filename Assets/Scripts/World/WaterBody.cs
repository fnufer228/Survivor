using System.Collections.Generic;
using UnityEngine;

public class WaterBody : MonoBehaviour
{
    static readonly List<WaterBody> Active = new List<WaterBody>();
    const float SeaSand = 2.6f;
    const float LakeSand = 0.75f;
    const float SmallestLake = 16f;

    [Tooltip("Middle of the water. The height is the water surface")]
    [SerializeField] Vector3[] points = new Vector3[0];
    [Tooltip("Half of the width at every point")]
    [SerializeField] float[] radii = new float[0];
    [Tooltip("Nothing grows this close above the water")]
    [SerializeField] float shore = 0.2f;
    [Tooltip("Covers everything below its level")]
    [SerializeField] bool ocean;
    [SerializeField] float oceanLevel;
    [Tooltip("Makes the sound of a stream")]
    [SerializeField] bool flowing;

    Vector2 _min;
    Vector2 _max;

    public void Setup(Vector3[] middle, float[] halfWidths)
    {
        flowing = middle.Length > 1;
        points = middle;
        radii = halfWidths;
    }

    public void SetupOcean(float level, float beach)
    {
        ocean = true;
        oceanLevel = level;
        shore = beach;
    }

    void Awake()
    {
        if (ocean)
        {
            HasOcean = true;
            OceanLevel = oceanLevel;
        }
        _min = Vector2.positiveInfinity;
        _max = Vector2.negativeInfinity;
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 point = new Vector2(points[i].x, points[i].z);
            _min = Vector2.Min(_min, point - Vector2.one * radii[i]);
            _max = Vector2.Max(_max, point + Vector2.one * radii[i]);
        }
    }

    void OnEnable() => Active.Add(this);

    void OnDisable() => Active.Remove(this);

    public static bool HasOcean { get; private set; }
    public static float OceanLevel { get; private set; }

    public static bool TryGetNearest(Vector3 position, out Vector3 point, out float distance)
    {
        point = position;
        distance = float.MaxValue;
        Vector2 from = new Vector2(position.x, position.z);
        foreach (WaterBody body in Active)
        {
            if (body.ocean || !body.flowing) continue;
            for (int i = 0; i < body.points.Length - 1; i++)
            {
                Vector2 start = new Vector2(body.points[i].x, body.points[i].z);
                Vector2 way = new Vector2(body.points[i + 1].x, body.points[i + 1].z) - start;
                float along = Mathf.Clamp01(Vector2.Dot(from - start, way) / Mathf.Max(0.0001f, way.sqrMagnitude));
                float radius = Mathf.Lerp(body.radii[i], body.radii[i + 1], along);
                Vector2 middle = start + way * along;
                Vector2 outward = from - middle;
                float gap = outward.magnitude;
                float away = Mathf.Max(0f, gap - radius);
                if (away >= distance) continue;
                distance = away;
                Vector2 bank = middle + outward / Mathf.Max(0.001f, gap) * Mathf.Min(gap, radius * 0.8f);
                point = new Vector3(bank.x, Mathf.Lerp(body.points[i].y, body.points[i + 1].y, along), bank.y);
            }
        }
        return distance < float.MaxValue;
    }

    public static bool TryGetStill(Vector3 position, float reach, out Vector3 point)
    {
        point = position;
        int found = 0;
        foreach (WaterBody body in Active)
        {
            if (body.ocean || body.points.Length != 1) continue;
            Vector3 middle = body.points[0];
            if (new Vector2(position.x - middle.x, position.z - middle.z).magnitude > reach + body.radii[0]) continue;
            found++;
            if (Random.Range(0, found) > 0) continue;
            float angle = Random.Range(0f, Mathf.PI * 2f);
            point = middle + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * body.radii[0] * 0.85f;
        }
        return found > 0;
    }

    public static bool TryGetSurface(Vector3 position, out float surface)
    {
        surface = float.MinValue;
        foreach (WaterBody body in Active)
            if (body.Contains(position, out float height)) surface = Mathf.Max(surface, height);
        return surface > float.MinValue;
    }

    public static bool IsInland(Vector3 position)
    {
        foreach (WaterBody body in Active)
            if (!body.ocean && body.Contains(position, out float height) && height > OceanLevel + 0.15f) return true;
        return false;
    }

    public static float Depth(Vector3 position)
    {
        return TryGetSurface(position, out float surface) ? Mathf.Max(0f, surface - position.y) : 0f;
    }

    public static bool IsWet(Vector3 ground)
    {
        foreach (WaterBody body in Active)
            if (body.Contains(ground, out float height) && ground.y < height + body.shore) return true;
        return false;
    }

    public static bool IsBeach(Vector3 ground)
    {
        foreach (WaterBody body in Active)
        {
            if (body.ocean)
            {
                if (ground.y < body.oceanLevel + SeaSand) return true;
                continue;
            }
            if (body.points.Length != 1 || body.radii[0] < SmallestLake || ground.y > body.points[0].y + LakeSand) continue;
            Vector2 away = new Vector2(ground.x - body.points[0].x, ground.z - body.points[0].z);
            if (away.magnitude < body.radii[0] * 1.25f) return true;
        }
        return false;
    }

    bool Contains(Vector3 position, out float height)
    {
        height = float.MinValue;
        if (ocean)
        {
            height = oceanLevel;
            return position.y < oceanLevel + shore;
        }
        if (position.x < _min.x || position.z < _min.y || position.x > _max.x || position.z > _max.y) return false;

        Vector2 point = new Vector2(position.x, position.z);
        if (points.Length == 1)
        {
            height = points[0].y;
            return (point - new Vector2(points[0].x, points[0].z)).sqrMagnitude <= radii[0] * radii[0];
        }

        float best = 1f;
        for (int i = 0; i < points.Length - 1; i++)
        {
            Vector2 from = new Vector2(points[i].x, points[i].z);
            Vector2 way = new Vector2(points[i + 1].x, points[i + 1].z) - from;
            float along = Mathf.Clamp01(Vector2.Dot(point - from, way) / Mathf.Max(0.0001f, way.sqrMagnitude));
            float radius = Mathf.Lerp(radii[i], radii[i + 1], along);
            float share = (point - from - way * along).magnitude / radius;
            if (share > best) continue;
            best = share;
            height = Mathf.Lerp(points[i].y, points[i + 1].y, along);
        }
        return height > float.MinValue;
    }
}