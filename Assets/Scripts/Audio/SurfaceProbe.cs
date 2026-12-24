using System.Collections.Generic;
using UnityEngine;

public static class SurfaceProbe
{
    const int Mask = 1 | 1 << 7 | 1 << 10;
    const int BuildingLayer = 10;

    class Paint
    {
        public Color32[] colors;
        public int[] triangles;
    }

    static readonly Dictionary<int, Paint> Paints = new Dictionary<int, Paint>();

    public static bool TryGet(Vector3 feet, float reach, out Surface surface)
    {
        surface = Surface.Grass;
        bool wet = WaterBody.Depth(feet) > 0.07f;
        if (!Physics.Raycast(feet + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 0.5f + reach, Mask, QueryTriggerInteraction.Ignore))
        {
            surface = Surface.Water;
            return wet;
        }
        surface = wet ? Surface.Water : Read(hit);
        return true;
    }

    public static Surface Read(RaycastHit hit)
    {
        GameObject ground = hit.collider.gameObject;
        if (ground.layer == BuildingLayer) return Surface.Wood;

        if (hit.collider is MeshCollider mesh && hit.triangleIndex >= 0 && TryGetColor(mesh, hit.triangleIndex, out Color color))
            return FromColor(color, hit.point);

        string name = ground.name;
        if (name.Contains("Stone") || name.Contains("Rock") || name.Contains("Boulder")) return Surface.Rock;
        if (name.Contains("Log") || name.Contains("Stump") || name.Contains("Wood")) return Surface.Wood;
        return Surface.Dirt;
    }

    static bool TryGetColor(MeshCollider collider, int triangle, out Color color)
    {
        color = Color.black;
        Mesh mesh = collider.sharedMesh;
        if (mesh == null || !mesh.isReadable) return false;

        int id = mesh.GetInstanceID();
        if (!Paints.TryGetValue(id, out Paint paint))
        {
            paint = new Paint { colors = mesh.colors32, triangles = mesh.triangles };
            Paints[id] = paint;
        }
        if (paint.colors.Length == 0 || triangle * 3 >= paint.triangles.Length) return false;
        color = paint.colors[paint.triangles[triangle * 3]];
        return true;
    }

    static Surface FromColor(Color color, Vector3 point)
    {
        float high = Mathf.Max(color.r, color.g, color.b);
        float low = Mathf.Min(color.r, color.g, color.b);
        if (low > 0.33f && color.b >= color.r * 0.9f) return Surface.Snow;
        if (WaterBody.IsBeach(point) && color.r > color.g) return Surface.Sand;
        if (high - low < high * 0.36f) return Surface.Rock;
        if (color.g > color.r * 0.82f) return Surface.Grass;
        return color.r > 0.4f ? Surface.Sand : Surface.Dirt;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() => Paints.Clear();
}