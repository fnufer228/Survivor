using System.Collections.Generic;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using UnityEngine.Serialization;
using Hashtable = ExitGames.Client.Photon.Hashtable;

[RequireComponent(typeof(PhotonView))]
public class ResourceManager : MonoBehaviourPunCallbacks
{
    public const string SeedKey = "seed";
    public static ResourceManager Instance { get; private set; }
    

    [Header("Generation")]
    [SerializeField] ResourceType[] types;
    [SerializeField] int count = 3000;
    [Tooltip("Size of the spawn area around this object")]
    [SerializeField] Vector2 areaSize = new Vector2(500f, 500f);
    [SerializeField] LayerMask groundMask;
    [SerializeField] float maxSlope = 35f;
    [Tooltip("Nothing grows higher than this")]
    [SerializeField] float treeLine = 62f;

    [Header("Dense forest")]
    [Tooltip("Extra trees and bushes around the camp")]
    [SerializeField, Min(0)] int forestCount = 3200;
    [SerializeField] Vector3 forestCenter = new Vector3(0f, 0f, 6f);
    [SerializeField] float forestRadius = 190f;
    [Tooltip("Nothing grows inside this radius around the forest center")]
    [SerializeField] float clearRadius = 17f;
    [SerializeField] float treeSpacing = 3.6f;
    [SerializeField] float bushSpacing = 1.7f;
    [Tooltip("Size of thickets and glades. Smaller numbers make them bigger")]
    [SerializeField] float gladeScale = 0.035f;
    [SerializeField, Range(0f, 1f)] float gladeLevel = 0.38f;

    [Header("Mushrooms")]
    [Tooltip("Small things collected by hand under the trees")]
    [SerializeField] ResourceType[] smallTypes;
    [SerializeField, Min(0)] int smallCount = 1100;
    [Tooltip("Distance to the nearest tree or bush")]
    [SerializeField] Vector2 smallTreeDistance = new Vector2(0.75f, 3.2f);

    [FormerlySerializedAs("maxHitDistance")]
    [Header("Validation")]
    [Tooltip("Max distance from player to resource when hitting (with lag tolerance)")]
    [SerializeField] float maxReachDistance = 6f;

    [Header("Drops")]
    [Tooltip("Height the items fall from")]
    [SerializeField] float bushDropHeight = 1.1f;
    [SerializeField] float treeDropHeight = 2.4f;

    [Header("Respawn")]
    [SerializeField] float respawnCheckInterval = 1f;
    [Tooltip("Do not respawn if a player is within this radius")]
    [SerializeField] float playerBlockRadius = 1.5f;
    [SerializeField] LayerMask playerMask;

    public event System.Action<ResourceType> LocalHarvested;
    public event System.Action Generated;
    public bool IsGenerated => generated;
    public IReadOnlyList<ResourceNode> Nodes => nodes;

    readonly List<ResourceNode> nodes = new List<ResourceNode>();
    readonly Dictionary<int, int> removedAt = new Dictionary<int, int>();
    readonly Dictionary<int, int> damage = new Dictionary<int, int>();
    readonly List<int> toRespawn = new List<int>();

    bool generated;
    float nextCheck;

    void Awake() => Instance = this;

    void Start()
    {
        TryBegin();
    }

    public override void OnJoinedRoom()
    {
        TryBegin();
    }

    private void TryBegin()
    {
        if (!PhotonNetwork.InRoom)
        {
            Debug.LogError("ResourceManager: scene started outside of a Photon room");
            return;
        }

        var props = PhotonNetwork.CurrentRoom.CustomProperties;
        if (props.TryGetValue(SeedKey, out object seed))
        {
            Begin((int)seed);
        }
        else if (PhotonNetwork.IsMasterClient)
        {
            int newSeed = Random.Range(int.MinValue, int.MaxValue);
            PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { SeedKey, newSeed } });
            Begin(newSeed);
        }
    }

    public override void OnRoomPropertiesUpdate(Hashtable changed)
    {
        if (!generated && changed.TryGetValue(SeedKey, out object seed))
            Begin((int)seed);
    }

    void Begin(int seed)
    {
        if (generated) return;
        Generate(seed);
        generated = true;
        Generated?.Invoke();

        if (!PhotonNetwork.IsMasterClient)
            photonView.RPC(nameof(RPC_RequestState), RpcTarget.MasterClient);
    }

    void Generate(int seed)
    {
        var rng = new System.Random(seed);

        float totalWeight = 0f;
        foreach (var t in types)
        {
            if (t == null || t.prefab == null)
            {
                Debug.LogError("ResourceManager: Types has an empty entry or a type without prefab", this);
                return;
            }
            totalWeight += Mathf.Max(0f, t.spawnWeight);
        }

        for (int i = 0; i < count; i++)
        {
            float x = (float)rng.NextDouble();
            float z = (float)rng.NextDouble();
            float pick = (float)rng.NextDouble() * totalWeight;
            float rotY = (float)rng.NextDouble() * 360f;
            float scale = 0.85f + (float)rng.NextDouble() * 0.45f;
            float luck = (float)rng.NextDouble();

            nodes.Add(null);

            Vector3 origin = transform.position +
                new Vector3((x - 0.5f) * areaSize.x, 1000f, (z - 0.5f) * areaSize.y);
            if (Thicket(origin, gladeScale) < gladeLevel && luck > 0.12f) continue;

            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 2000f, groundMask)) continue;
            if (Vector3.Angle(hit.normal, Vector3.up) > maxSlope || hit.point.y > treeLine) continue;
            if (FlatDistance(hit.point, forestCenter) < clearRadius) continue;
            if (WaterBody.IsWet(hit.point)) continue;

            Place(i, PickType(pick), hit.point, rotY, scale);
        }

        GenerateForest(rng, totalWeight);
    }

    void GenerateForest(System.Random rng, float totalWeight)
    {
        var taken = new Dictionary<Vector2Int, List<Vector3>>();
        foreach (ResourceNode node in nodes)
            if (node != null && FlatDistance(node.transform.position, forestCenter) < forestRadius + treeSpacing)
                Occupy(taken, node.transform.position, Spacing(node.Type));

        for (int i = 0; i < forestCount; i++)
        {
            float around = (float)rng.NextDouble() * Mathf.PI * 2f;
            float away = (float)rng.NextDouble();
            float pick = (float)rng.NextDouble() * totalWeight;
            float rotY = (float)rng.NextDouble() * 360f;
            float scale = 0.8f + (float)rng.NextDouble() * 0.45f;
            float luck = (float)rng.NextDouble();

            int id = nodes.Count;
            nodes.Add(null);

            float radius = Mathf.Sqrt(Mathf.Lerp(clearRadius * clearRadius, forestRadius * forestRadius, away));
            Vector3 point = forestCenter + new Vector3(Mathf.Cos(around) * radius, 0f, Mathf.Sin(around) * radius);
            float thicket = Thicket(point, gladeScale);
            if (thicket < gladeLevel && luck > 0.15f) continue;

            point.y = transform.position.y + 1000f;
            if (!Physics.Raycast(point, Vector3.down, out RaycastHit hit, 2000f, groundMask)) continue;
            if (Vector3.Angle(hit.normal, Vector3.up) > maxSlope) continue;

            if (WaterBody.IsWet(hit.point)) continue;

            ResourceType type = PickType(pick);
            float spacing = Spacing(type);
            if (IsTaken(taken, hit.point, spacing)) continue;

            Occupy(taken, hit.point, spacing);
            Place(id, type, hit.point, rotY, scale);
        }

        GenerateSmall(rng, taken);
    }

    void GenerateSmall(System.Random rng, Dictionary<Vector2Int, List<Vector3>> taken)
    {
        if (smallTypes == null || smallTypes.Length == 0) return;

        for (int i = 0; i < smallCount; i++)
        {
            float around = (float)rng.NextDouble() * Mathf.PI * 2f;
            float away = (float)rng.NextDouble();
            int pick = rng.Next(smallTypes.Length);
            float rotY = (float)rng.NextDouble() * 360f;
            float scale = 0.8f + (float)rng.NextDouble() * 0.5f;

            int id = nodes.Count;
            nodes.Add(null);
            if (smallTypes[pick] == null || smallTypes[pick].prefab == null) continue;

            float radius = Mathf.Sqrt(Mathf.Lerp(clearRadius * clearRadius, forestRadius * forestRadius, away));
            Vector3 point = forestCenter + new Vector3(Mathf.Cos(around) * radius, 0f, Mathf.Sin(around) * radius);
            float nearest = NearestTaken(taken, point);
            if (nearest < smallTreeDistance.x || nearest > smallTreeDistance.y) continue;

            point.y = transform.position.y + 1000f;
            if (!Physics.Raycast(point, Vector3.down, out RaycastHit hit, 2000f, groundMask)) continue;
            if (Vector3.Angle(hit.normal, Vector3.up) > maxSlope) continue;

            if (WaterBody.IsWet(hit.point)) continue;

            Place(id, smallTypes[pick], hit.point, rotY, scale);
        }
    }

    static float NearestTaken(Dictionary<Vector2Int, List<Vector3>> taken, Vector3 point)
    {
        Vector2Int cell = Cell(point);
        float nearest = float.MaxValue;
        for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
            {
                if (!taken.TryGetValue(cell + new Vector2Int(x, z), out List<Vector3> list)) continue;
                foreach (Vector3 other in list) nearest = Mathf.Min(nearest, FlatDistance(other, point));
            }
        return nearest;
    }

    float LowestGround(Vector3 point, float radius)
    {
        float lowest = point.y;
        if (radius <= 0f) return lowest;
        for (int i = 0; i < 6; i++)
        {
            float angle = i * Mathf.PI / 3f;
            Vector3 from = point + new Vector3(Mathf.Cos(angle) * radius, 6f, Mathf.Sin(angle) * radius);
            if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, 14f, groundMask)) lowest = Mathf.Min(lowest, hit.point.y);
        }
        return lowest;
    }

    void Place(int id, ResourceType type, Vector3 point, float rotY, float scale)
    {
        point.y -= Mathf.Clamp(point.y - LowestGround(point, type.footRadius * scale), 0f, type.footRadius * scale);
        GameObject go = Instantiate(type.prefab, point, Quaternion.Euler(0f, rotY, 0f), transform);
        go.transform.localScale *= scale;

        if (!go.TryGetComponent(out ResourceNode node))
            node = go.AddComponent<ResourceNode>();

        node.Init(id, type);
        nodes[id] = node;
    }

    public static float Thicket(Vector3 point, float scale)
    {
        float grove = Mathf.PerlinNoise(1137.3f + point.x * scale, 1911.7f + point.z * scale);
        float forest = Mathf.PerlinNoise(1420.1f + point.x * scale * 0.22f, 1033.9f + point.z * scale * 0.22f);
        return grove * 0.65f + forest * 0.35f;
    }

    const float CellSize = 4f;

    float Spacing(ResourceType type) => type.maxHealth >= 30 ? treeSpacing : bushSpacing;

    static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    static Vector2Int Cell(Vector3 point) => new Vector2Int(Mathf.FloorToInt(point.x / CellSize), Mathf.FloorToInt(point.z / CellSize));

    static void Occupy(Dictionary<Vector2Int, List<Vector3>> taken, Vector3 point, float spacing)
    {
        Vector2Int cell = Cell(point);
        if (!taken.TryGetValue(cell, out List<Vector3> list)) taken[cell] = list = new List<Vector3>();
        list.Add(new Vector3(point.x, spacing, point.z));
    }

    static bool IsTaken(Dictionary<Vector2Int, List<Vector3>> taken, Vector3 point, float spacing)
    {
        Vector2Int cell = Cell(point);
        for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
            {
                if (!taken.TryGetValue(cell + new Vector2Int(x, z), out List<Vector3> list)) continue;
                foreach (Vector3 other in list)
                    if (FlatDistance(other, point) < (other.y + spacing) * 0.5f) return true;
            }
        return false;
    }

    ResourceType PickType(float pick)
    {
        foreach (var t in types)
        {
            if (pick < t.spawnWeight) return t;
            pick -= t.spawnWeight;
        }
        return types[types.Length - 1];
    }

    bool IsValid(int id) => id >= 0 && id < nodes.Count && nodes[id] != null;

    public void Hit(ResourceNode node, int dmg = 1)
    {
        if (!generated || node == null) return;
        photonView.RPC(nameof(RPC_RequestHit), RpcTarget.MasterClient, node.Id, dmg);
    }

    [PunRPC]
    void RPC_Hit(int id)
    {
        if (IsValid(id)) nodes[id].PlayHit();
    }

    [PunRPC]
    void RPC_Removed(int id, int serverTime, int actor)
    {
        if (!IsValid(id)) return;

        removedAt[id] = serverTime;
        ResourceNode node = nodes[id];
        node.PlayBroken();
        node.Hide();

        if (actor != PhotonNetwork.LocalPlayer.ActorNumber) return;

        if (node.Type.harvestMode == HarvestMode.Pickup)
            Loot.GiveLocal(node.Type, 1);

        LocalHarvested?.Invoke(node.Type);
    }

    void Update()
    {
        if (!generated || !PhotonNetwork.IsMasterClient || Time.time < nextCheck) return;
        nextCheck = Time.time + respawnCheckInterval;

        int now = PhotonNetwork.ServerTimestamp;
        toRespawn.Clear();

        foreach (var kv in removedAt)
        {
            ResourceNode node = nodes[kv.Key];
            float seconds = node.Type.respawnSeconds;
            if (seconds <= 0f) continue;

            int elapsedMs = unchecked(now - kv.Value);
            if (elapsedMs < seconds * 1000f) continue;

            if (Physics.CheckSphere(node.transform.position, playerBlockRadius, playerMask)) continue;

            toRespawn.Add(kv.Key);
        }

        if (toRespawn.Count > 0)
            photonView.RPC(nameof(RPC_Respawn), RpcTarget.All, toRespawn.ToArray());
    }

    [PunRPC]
    void RPC_Respawn(int[] ids)
    {
        foreach (int id in ids)
        {
            if (!IsValid(id)) continue;
            removedAt.Remove(id);
            damage.Remove(id);
            nodes[id].PlayRespawn();
        }
    }

    [PunRPC]
    void RPC_RequestState(PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient) return;

        var ids = new int[removedAt.Count];
        var times = new int[removedAt.Count];
        int i = 0;
        foreach (var kv in removedAt)
        {
            ids[i] = kv.Key;
            times[i] = kv.Value;
            i++;
        }
        photonView.RPC(nameof(RPC_State), info.Sender, ids, times);
    }

    [PunRPC]
    void RPC_State(int[] ids, int[] times)
    {
        for (int i = 0; i < ids.Length; i++)
        {
            if (!IsValid(ids[i])) continue;
            removedAt[ids[i]] = times[i];
            nodes[ids[i]].Hide();
        }
    }
    public void Pickup(ResourceNode node)
    {
        if (!generated || node == null) return;
        photonView.RPC(nameof(RPC_RequestPickup), RpcTarget.MasterClient, node.Id);
    }
    [PunRPC]
    void RPC_RequestHit(int id, int dmg, PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient || !CanAct(id, HarvestMode.Hit, info.Sender)) return;
 
        ResourceNode node = nodes[id];
        damage.TryGetValue(id, out int total);
        total += Mathf.Clamp(dmg, 1, 100);
 
        if (total < node.Type.maxHealth)
        {
            damage[id] = total;
            photonView.RPC(nameof(RPC_Hit), RpcTarget.All, id);
            return;
        }
 
        damage.Remove(id);
        Remove(node, info.Sender);
    }
    [PunRPC]
    void RPC_RequestPickup(int id, PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient || !CanAct(id, HarvestMode.Pickup, info.Sender)) return;
        Remove(nodes[id], info.Sender);
    }
 
    void Remove(ResourceNode node, Player sender)
    {
        photonView.RPC(nameof(RPC_Removed), RpcTarget.All,
            node.Id, PhotonNetwork.ServerTimestamp, sender.ActorNumber);
        SpawnWorldDrops(node, sender);
    }
 
    void SpawnWorldDrops(ResourceNode node, Player sender)
    {
        if (node.Type.drop == null || node.Type.drop.item == null || node.Type.harvestMode == HarvestMode.Pickup) return;
        if (DropManager.Instance == null) return;
        float height = node.Type.maxHealth >= 30 ? treeDropHeight : bushDropHeight;
        if (node.Type.maxHealth >= 30)
        {
            Transform cutter = PlayerDeath.FindBody(sender);
            Vector3 away = cutter != null ? node.transform.position - cutter.position : Vector3.zero;
            DropManager.Instance.Fell(node.Type.drop, node.transform.position, away);
        }
        else
        {
            DropManager.Instance.SpawnDrops(node.Type.drop, node.transform.position, height);
        }
        if (node.Type.extraDrops == null) return;
        foreach (RandomDrop extra in node.Type.extraDrops)
            DropManager.Instance.SpawnRandom(extra, node.transform.position, height);
    }
    bool CanAct(int id, HarvestMode mode, Player sender) =>
        IsValid(id) &&
        !removedAt.ContainsKey(id) &&
        nodes[id].Type.harvestMode == mode &&
        NetworkPlayer.IsNear(sender, nodes[id].transform.position, maxReachDistance);
}
