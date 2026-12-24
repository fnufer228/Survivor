using UnityEngine;

public static class BushField
{
    const int Mask = 1 << 6;
    const float SearchRadius = 1.7f;

    static readonly Collider[] Found = new Collider[24];

    public static int Collect(Vector3 position, Collider[] result)
    {
        int count = Physics.OverlapSphereNonAlloc(position + Vector3.up * 0.4f, SearchRadius, result, Mask, QueryTriggerInteraction.Collide);
        int kept = 0;
        for (int i = 0; i < count; i++)
            if (IsBush(result[i], out _)) result[kept++] = result[i];
        return kept;
    }

    public static bool IsBush(Collider collider, out ResourceNode node)
    {
        node = collider.GetComponentInParent<ResourceNode>();
        return node != null && node.Type != null && !node.Type.needsTool && node.Type.harvestMode == HarvestMode.Hit;
    }

    public static ResourceNode Inside(Vector3 position, out float depth)
    {
        depth = 0f;
        ResourceNode best = null;
        int count = Collect(position, Found);
        for (int i = 0; i < count; i++)
        {
            Bounds bounds = Found[i].bounds;
            if (position.y > bounds.max.y + 0.1f) continue;
            float radius = Mathf.Max(bounds.extents.x, bounds.extents.z) * 1.35f + 0.18f;
            Vector2 away = new Vector2(position.x - bounds.center.x, position.z - bounds.center.z);
            float inside = 1f - away.magnitude / radius;
            if (inside <= depth) continue;
            depth = inside;
            best = Found[i].GetComponentInParent<ResourceNode>();
        }
        return best;
    }
}