using UnityEngine;

public class BuildingDebris : MonoBehaviour
{
    const float LifeTime = 4f;
    const float ShrinkTime = 0.8f;
    const int DebrisLayer = 2;

    float _dieAt;
    Vector3 _scale;

    public static void Spawn(MeshRenderer source, Vector3 center, Vector3 push)
    {
        if (!source.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null) return;

        var piece = new GameObject("Debris_" + source.name) { layer = DebrisLayer };
        piece.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
        piece.transform.localScale = source.transform.lossyScale;
        piece.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
        piece.AddComponent<MeshRenderer>().sharedMaterials = source.sharedMaterials;

        BoxCollider box = piece.AddComponent<BoxCollider>();
        box.center = filter.sharedMesh.bounds.center;
        box.size = filter.sharedMesh.bounds.size * 0.8f;

        Rigidbody body = piece.AddComponent<Rigidbody>();
        body.excludeLayers = LayerMask.GetMask("Player", "PickUp", "Enemy", "Weapon", "Building", "Ignore Raycast");
        body.maxDepenetrationVelocity = 2f;
        Vector3 outward = source.bounds.center - center;
        outward.y = 0f;
        body.linearVelocity = push + outward * 1.5f + Vector3.up * Random.Range(1f, 2.4f) + Random.insideUnitSphere * 0.6f;
        body.angularVelocity = Random.insideUnitSphere * 4f + Vector3.Cross(Vector3.up, push) * 0.8f;

        BuildingDebris debris = piece.AddComponent<BuildingDebris>();
        debris._dieAt = Time.time + LifeTime;
        debris._scale = piece.transform.localScale;
    }

    void Update()
    {
        float left = _dieAt - Time.time;
        if (left <= 0f)
        {
            Destroy(gameObject);
            return;
        }
        if (left < ShrinkTime) transform.localScale = _scale * (left / ShrinkTime);
    }
}
