using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

[RequireComponent(typeof(PhotonView))]
public class DropManager : MonoBehaviourPunCallbacks
{
    public static DropManager Instance { get; private set; }
    public static event System.Action<PickupItemType, int> LocalPicked;

    [Tooltip("Every Pickup Item that can be dropped. Same order on all clients")]
    [SerializeField] PickupItemType[] itemTypes;
    [SerializeField] float scatterRadius = 1.5f;
    [SerializeField] LayerMask groundMask;

    [Header("Falling out of bushes and trees")]
    [SerializeField] float tossSpeed = 1.7f;
    [SerializeField] float tossUp = 2.2f;
    [SerializeField] float tossSpin = 7f;

    [Header("Logs of a cut tree")]
    [Tooltip("The log starts standing in place of the trunk, leaning this much")]
    [SerializeField] float fellLean = 14f;
    [SerializeField] float fellSpeed = 0.45f;
    [SerializeField] float fellSpin = 1.1f;

    [Header("Validation")]
    [SerializeField] float maxReachDistance = 5f;
    [SerializeField] float maxThrowDistance = 120f;
    [SerializeField] float maxTossSpeed = 14f;

    [Header("Lifetime")]
    [Tooltip("Seconds before a drop disappears. 0 = never")]
    [SerializeField] float lifetimeSeconds = 600f;
    [SerializeField] float checkInterval = 2f;

    readonly Dictionary<int, DroppedItem> drops = new Dictionary<int, DroppedItem>();
    readonly List<int> expired = new List<int>();

    int nextId;
    float nextCheck;
    bool stateRequested;

    void Awake() => Instance = this;

    void Start() => RequestStateIfNeeded();

    public override void OnJoinedRoom() => RequestStateIfNeeded();

    void RequestStateIfNeeded()
    {
        if (stateRequested || !PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient) return;
        stateRequested = true;
        photonView.RPC(nameof(RPC_RequestState), RpcTarget.MasterClient);
    }

    public void SpawnDrops(DropEntry entry, Vector3 center, float height)
    {
        if (!PhotonNetwork.IsMasterClient || entry == null || entry.item == null) return;

        int min = Mathf.Max(0, entry.min);
        int amount = Random.Range(min, Mathf.Max(min, entry.max) + 1);
        for (int i = 0; i < amount; i++) Toss(entry.item, center, height);
    }

    public void SpawnRandom(RandomDrop drop, Vector3 center, float height)
    {
        if (!PhotonNetwork.IsMasterClient || drop == null || drop.item == null) return;

        int amount = Random.Range(drop.min, Mathf.Max(drop.min, drop.max) + 1);
        for (int i = 0; i < amount; i++) Toss(drop.item, center, height);
    }

    public void Spawn(PickupItemType type, Vector3 center)
    {
        if (!PhotonNetwork.IsMasterClient || type == null) return;

        int index = System.Array.IndexOf(itemTypes, type);
        if (index < 0)
        {
            Debug.LogError($"DropManager: {type.name} is not in Item Types", this);
            return;
        }

        Vector2 offset = Random.insideUnitCircle * scatterRadius;
        Vector3 pos = center + new Vector3(offset.x, 0f, offset.y);
        if (Physics.Raycast(pos + Vector3.up * 50f, Vector3.down, out RaycastHit hit, 100f, groundMask))
            pos = hit.point;

        Vector3 angles = new Vector3(0f, Random.Range(0f, 360f), 0f);
        int id = nextId++;

        photonView.RPC(nameof(RPC_Spawn), RpcTarget.All, id, index, pos, angles, PhotonNetwork.ServerTimestamp);
    }

    void Toss(PickupItemType type, Vector3 center, float height)
    {
        int index = System.Array.IndexOf(itemTypes, type);
        if (index < 0)
        {
            Debug.LogError($"DropManager: {type.name} is not in Item Types", this);
            return;
        }

        float around = Random.Range(0f, Mathf.PI * 2f);
        Vector3 outward = new Vector3(Mathf.Cos(around), 0f, Mathf.Sin(around));
        Vector3 pos = center + outward * 0.25f + Vector3.up * (height * Random.Range(0.6f, 1f));
        Vector3 angles = new Vector3(Random.Range(-40f, 40f), Random.Range(0f, 360f), Random.Range(-40f, 40f));
        Vector3 velocity = outward * (tossSpeed * Random.Range(0.6f, 1.2f)) + Vector3.up * (tossUp * Random.Range(0.6f, 1.1f));
        Vector3 spin = Random.insideUnitSphere * tossSpin;
        int id = nextId++;

        photonView.RPC(nameof(RPC_Toss), RpcTarget.All, id, index, pos, angles, velocity, spin, PhotonNetwork.ServerTimestamp);
    }

    public void Fell(DropEntry entry, Vector3 foot, Vector3 direction)
    {
        if (!PhotonNetwork.IsMasterClient || entry == null || entry.item == null || entry.item.prefab == null) return;

        int index = System.Array.IndexOf(itemTypes, entry.item);
        if (index < 0 || !entry.item.prefab.TryGetComponent(out CapsuleCollider body))
        {
            SpawnDrops(entry, foot, 1f);
            return;
        }

        direction.y = 0f;
        if (direction.sqrMagnitude < 0.01f) direction = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
        direction.Normalize();

        Vector3 scale = entry.item.prefab.transform.localScale;
        float half = body.height * scale.x * 0.5f;
        int min = Mathf.Max(0, entry.min);
        int amount = Random.Range(min, Mathf.Max(min, entry.max) + 1);
        for (int i = 0; i < amount; i++)
        {
            Vector3 way = Quaternion.Euler(0f, Random.Range(-12f, 12f) + 360f * i / amount, 0f) * direction;
            Vector3 axis = Vector3.Cross(Vector3.up, way);
            Quaternion rotation = Quaternion.AngleAxis(fellLean, axis) * Quaternion.LookRotation(way) * Quaternion.Euler(0f, 0f, 90f);
            Vector3 center = foot + Vector3.up * (half + 0.2f) + way * (0.25f + 0.8f * (amount > 1 ? 1f : 0f));
            Vector3 position = center - rotation * Vector3.Scale(body.center, scale);
            photonView.RPC(nameof(RPC_Toss), RpcTarget.All, nextId++, index, position, rotation.eulerAngles, way * fellSpeed, axis * fellSpin, PhotonNetwork.ServerTimestamp);
        }
    }

    [PunRPC]
    void RPC_Toss(int id, int typeIndex, Vector3 pos, Vector3 angles, Vector3 velocity, Vector3 spin, int spawnTime)
    {
        SpawnLocal(id, typeIndex, pos, angles, spawnTime);
        if (drops.TryGetValue(id, out DroppedItem item))
            item.gameObject.AddComponent<DropTumble>().Begin(item, velocity, spin, groundMask);
    }

    public void Settle(DroppedItem item)
    {
        if (!PhotonNetwork.IsMasterClient || item == null || !drops.ContainsKey(item.Id)) return;
        photonView.RPC(nameof(RPC_Settle), RpcTarget.Others, item.Id, item.transform.position, item.transform.eulerAngles);
    }

    [PunRPC]
    void RPC_Settle(int id, Vector3 pos, Vector3 angles)
    {
        if (!drops.TryGetValue(id, out DroppedItem item)) return;
        if (item.TryGetComponent(out DropTumble tumble)) tumble.MoveTo(pos, Quaternion.Euler(angles));
        else item.transform.SetPositionAndRotation(pos, Quaternion.Euler(angles));
    }

    public void RequestDrop(PickupItemType type, Vector3 position)
    {
        int index = System.Array.IndexOf(itemTypes, type);
        if (index < 0) return;
        photonView.RPC(nameof(RPC_RequestDrop), RpcTarget.MasterClient, index, position);
    }

    [PunRPC]
    void RPC_RequestDrop(int typeIndex, Vector3 position, PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient || typeIndex < 0 || typeIndex >= itemTypes.Length) return;
        if (!NetworkPlayer.IsNear(info.Sender, position, maxReachDistance)) return;

        Vector3 angles = new Vector3(0f, Random.Range(0f, 360f), 0f);
        int id = nextId++;
        photonView.RPC(nameof(RPC_Spawn), RpcTarget.All, id, typeIndex, position, angles, PhotonNetwork.ServerTimestamp);
    }

    public void RequestToss(PickupItemType type, Vector3 position, Quaternion rotation, Vector3 velocity, Vector3 spin)
    {
        int index = System.Array.IndexOf(itemTypes, type);
        if (index < 0) return;
        photonView.RPC(nameof(RPC_RequestToss), RpcTarget.MasterClient, index, position, rotation.eulerAngles, velocity, spin);
    }

    [PunRPC]
    void RPC_RequestToss(int typeIndex, Vector3 position, Vector3 angles, Vector3 velocity, Vector3 spin, PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient || typeIndex < 0 || typeIndex >= itemTypes.Length) return;
        if (!NetworkPlayer.IsNear(info.Sender, position, maxReachDistance)) return;

        velocity = Vector3.ClampMagnitude(velocity, maxTossSpeed);
        photonView.RPC(nameof(RPC_Toss), RpcTarget.All, nextId++, typeIndex, position, angles, velocity, spin, PhotonNetwork.ServerTimestamp);
    }

    public bool RequestThrownDrop(PickupItemType type, Vector3 position, Quaternion rotation)
    {
        int index = System.Array.IndexOf(itemTypes, type);
        if (index < 0) return false;
        photonView.RPC(nameof(RPC_RequestThrownDrop), RpcTarget.MasterClient, index, position, rotation.eulerAngles);
        return true;
    }

    [PunRPC]
    void RPC_RequestThrownDrop(int typeIndex, Vector3 position, Vector3 angles, PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient || typeIndex < 0 || typeIndex >= itemTypes.Length) return;
        if (!NetworkPlayer.IsNear(info.Sender, position, maxThrowDistance)) return;

        int id = nextId++;
        photonView.RPC(nameof(RPC_Spawn), RpcTarget.All, id, typeIndex, position, angles, PhotonNetwork.ServerTimestamp);
    }

    public void Pickup(DroppedItem item)
    {
        if (item == null) return;
        photonView.RPC(nameof(RPC_RequestPickup), RpcTarget.MasterClient, item.Id);
    }

    [PunRPC]
    void RPC_Spawn(int id, int typeIndex, Vector3 pos, Vector3 angles, int spawnTime)
    {
        SpawnLocal(id, typeIndex, pos, angles, spawnTime);
    }

    void SpawnLocal(int id, int typeIndex, Vector3 pos, Vector3 angles, int spawnTime)
    {
        if (drops.ContainsKey(id) || typeIndex < 0 || typeIndex >= itemTypes.Length) return;

        nextId = Mathf.Max(nextId, id + 1);

        PickupItemType type = itemTypes[typeIndex];
        if (type == null || type.prefab == null)
        {
            Debug.LogError($"DropManager: item type at index {typeIndex} has no prefab", this);
            return;
        }

        GameObject go = Instantiate(type.prefab, pos, Quaternion.Euler(angles), transform);
        if (!go.TryGetComponent(out DroppedItem item))
            item = go.AddComponent<DroppedItem>();

        item.Init(id, type, typeIndex, spawnTime);
        drops[id] = item;
    }

    [PunRPC]
    void RPC_RequestPickup(int id, PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient || !drops.TryGetValue(id, out DroppedItem item)) return;
        if (!NetworkPlayer.IsNear(info.Sender, item.transform.position, maxReachDistance)) return;

        photonView.RPC(nameof(RPC_Picked), RpcTarget.All, id, info.Sender.ActorNumber);
    }

    [PunRPC]
    void RPC_Picked(int id, int actor)
    {
        if (!drops.TryGetValue(id, out DroppedItem item)) return;

        PickupItemType type = item.Type;
        RemoveLocal(id);

        if (actor == PhotonNetwork.LocalPlayer.ActorNumber && type != null)
        {
            LocalPicked?.Invoke(type, type.amount);
            Loot.GiveLocal(type.ResolveInventoryItem(), type.amount);
        }
    }

    void Update()
    {
        if (!PhotonNetwork.IsMasterClient || lifetimeSeconds <= 0f || Time.time < nextCheck) return;
        nextCheck = Time.time + checkInterval;

        int now = PhotonNetwork.ServerTimestamp;
        expired.Clear();

        foreach (var kv in drops)
        {
            if (unchecked(now - kv.Value.SpawnTime) >= lifetimeSeconds * 1000f)
                expired.Add(kv.Key);
        }

        if (expired.Count > 0)
            photonView.RPC(nameof(RPC_Despawn), RpcTarget.All, expired.ToArray());
    }

    [PunRPC]
    void RPC_Despawn(int[] ids)
    {
        foreach (int id in ids) RemoveLocal(id);
    }

    void RemoveLocal(int id)
    {
        if (!drops.TryGetValue(id, out DroppedItem item)) return;
        drops.Remove(id);
        if (item != null) Destroy(item.gameObject);
    }

    [PunRPC]
    void RPC_RequestState(PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient) return;

        int n = drops.Count;
        var ids = new int[n];
        var typeIndices = new int[n];
        var transforms = new float[n * 6];
        var times = new int[n];

        int i = 0;
        foreach (DroppedItem item in drops.Values)
        {
            Vector3 p = item.transform.position;
            ids[i] = item.Id;
            typeIndices[i] = item.TypeIndex;
            times[i] = item.SpawnTime;
            Vector3 a = item.transform.eulerAngles;
            transforms[i * 6] = p.x;
            transforms[i * 6 + 1] = p.y;
            transforms[i * 6 + 2] = p.z;
            transforms[i * 6 + 3] = a.x;
            transforms[i * 6 + 4] = a.y;
            transforms[i * 6 + 5] = a.z;
            i++;
        }

        photonView.RPC(nameof(RPC_State), info.Sender, ids, typeIndices, transforms, times);
    }

    [PunRPC]
    void RPC_State(int[] ids, int[] typeIndices, float[] transforms, int[] times)
    {
        for (int i = 0; i < ids.Length; i++)
        {
            Vector3 pos = new Vector3(transforms[i * 6], transforms[i * 6 + 1], transforms[i * 6 + 2]);
            Vector3 angles = new Vector3(transforms[i * 6 + 3], transforms[i * 6 + 4], transforms[i * 6 + 5]);
            SpawnLocal(ids[i], typeIndices[i], pos, angles, times[i]);
        }
    }
}
