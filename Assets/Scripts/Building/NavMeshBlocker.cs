using UnityEngine;
using UnityEngine.AI;

public class NavMeshBlocker : MonoBehaviour
{
    void Start()
    {
        foreach (Collider col in GetComponentsInChildren<Collider>())
        {
            if (col.isTrigger || col.GetComponent<NavMeshObstacle>() != null) continue;

            Bounds bounds = LocalBounds(col);
            if (bounds.size.sqrMagnitude < 0.0001f) continue;

            NavMeshObstacle obstacle = col.gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = bounds.center;
            obstacle.size = bounds.size;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;
        }
    }

    static Bounds LocalBounds(Collider col)
    {
        switch (col)
        {
            case BoxCollider box:
                return new Bounds(box.center, box.size);
            case SphereCollider sphere:
                return new Bounds(sphere.center, Vector3.one * sphere.radius * 2f);
            case CapsuleCollider capsule:
                Vector3 size = Vector3.one * capsule.radius * 2f;
                size[capsule.direction] = Mathf.Max(capsule.height, capsule.radius * 2f);
                return new Bounds(capsule.center, size);
            case MeshCollider mesh when mesh.sharedMesh != null:
                return mesh.sharedMesh.bounds;
            default:
                return new Bounds(Vector3.zero, Vector3.zero);
        }
    }
}
