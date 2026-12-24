using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using UnityEngine.AI;

public class AnimalSpawner : MonoBehaviour
{
    [System.Serializable]
    public class Entry
    {
        public GameObject[] prefabs;
        [Tooltip("How many of them live in the forest at once")]
        [Min(0)] public int count = 5;
        public Vector2Int group = new Vector2Int(1, 1);
    }

    [SerializeField] Entry[] entries;
    [Tooltip("Distance from this object")]
    [SerializeField] Vector2 ring = new Vector2(38f, 130f);
    [Tooltip("New animals never appear closer than this to a player")]
    [SerializeField] float playerDistance = 32f;
    [SerializeField] float respawnInterval = 40f;
    [SerializeField] float groupSpread = 5f;
    [SerializeField] LayerMask groundMask = 1 << 7;

    readonly Dictionary<string, int> _alive = new Dictionary<string, int>();
    float _nextSpawn;
    bool _started;

    void Awake()
    {
        foreach (Entry entry in entries)
            foreach (GameObject prefab in entry.prefabs) NetworkPrefabPool.Register(prefab);
    }

    void Update()
    {
        if (!PhotonNetwork.InRoom || !PhotonNetwork.IsMasterClient || !NavMeshRuntimeBaker.IsRebuilt || Time.time < _nextSpawn) return;
        _nextSpawn = Time.time + respawnInterval;

        Count();
        foreach (Entry entry in entries)
        {
            int missing = entry.count - Alive(entry);
            if (_started) missing = Mathf.Min(missing, entry.group.y);
            while (missing > 0)
            {
                int size = Mathf.Min(missing, Random.Range(entry.group.x, entry.group.y + 1));
                if (!SpawnGroup(entry, Mathf.Max(1, size))) break;
                missing -= Mathf.Max(1, size);
            }
        }
        _started = true;
    }

    void Count()
    {
        _alive.Clear();
        foreach (Animal animal in Animal.Active)
        {
            string key = animal.name.Replace("(Clone)", "");
            _alive.TryGetValue(key, out int amount);
            _alive[key] = amount + 1;
        }
    }

    int Alive(Entry entry)
    {
        int total = 0;
        foreach (GameObject prefab in entry.prefabs)
            if (_alive.TryGetValue(prefab.name, out int amount)) total += amount;
        return total;
    }

    bool SpawnGroup(Entry entry, int size)
    {
        if (!FindPlace(out Vector3 center)) return false;

        for (int i = 0; i < size; i++)
        {
            Vector2 offset = i == 0 ? Vector2.zero : Random.insideUnitCircle * groupSpread;
            if (!NavMesh.SamplePosition(OnGround(center + new Vector3(offset.x, 0f, offset.y)), out NavMeshHit hit, 4f, NavMesh.AllAreas)) continue;
            GameObject prefab = entry.prefabs[Random.Range(0, entry.prefabs.Length)];
            PhotonNetwork.InstantiateRoomObject(prefab.name, hit.position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        }
        return true;
    }

    bool FindPlace(out Vector3 place)
    {
        for (int attempt = 0; attempt < 30; attempt++)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float radius = Mathf.Sqrt(Random.Range(ring.x * ring.x, ring.y * ring.y));
            Vector3 point = transform.position + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            point = OnGround(point);
            if (NearPlayer(point) || WaterBody.IsWet(point) || !NavMesh.SamplePosition(point, out NavMeshHit hit, 8f, NavMesh.AllAreas)) continue;
            place = hit.position;
            return true;
        }
        place = Vector3.zero;
        return false;
    }

    Vector3 OnGround(Vector3 point)
    {
        return Physics.Raycast(point + Vector3.up * 200f, Vector3.down, out RaycastHit hit, 400f, groundMask, QueryTriggerInteraction.Ignore) ? hit.point : point;
    }

    bool NearPlayer(Vector3 point)
    {
        foreach (NetworkHealth player in PlayerDeath.Players)
        {
            if (player == null) continue;
            Vector3 delta = player.transform.position - point;
            delta.y = 0f;
            if (delta.sqrMagnitude < playerDistance * playerDistance) return true;
        }
        return false;
    }
}