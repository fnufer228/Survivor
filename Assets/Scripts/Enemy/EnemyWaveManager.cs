using System;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using UnityEngine.AI;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using Random = UnityEngine.Random;

public class EnemyWaveManager : MonoBehaviour
{
    [Serializable]
    public class EnemyEntry
    {
        public GameObject prefab;
        [Min(1)] public int unlockNight = 1;
        [Min(0f)] public float weight = 1f;
    }

    public const string WaveNightKey = "waveNight";
    public const string WaveGroupsKey = "waveGroups";

    public static EnemyWaveManager Instance { get; private set; }

    [SerializeField] EnemyEntry[] enemies;

    [Header("Count")]
    [SerializeField] int baseCount = 4;
    [SerializeField] int countPerNight = 2;
    [SerializeField] int maxCount = 30;
    [SerializeField] int maxAlive = 40;
    [SerializeField, Min(1)] int groupsPerNight = 3;
    [Tooltip("Part of the night (0-1) during which all groups arrive")]
    [SerializeField, Range(0.05f, 1f)] float arrivalWindow = 0.6f;

    [Header("Scaling per night")]
    [SerializeField] float healthPerNight = 0.25f;
    [SerializeField] float damagePerNight = 0.15f;
    [SerializeField] float speedPerNight = 0.04f;
    [SerializeField] float maxSpeedMultiplier = 1.4f;

    [Header("Spawn")]
    [Tooltip("Used when there is no golden boulder in the scene")]
    [SerializeField] Transform fallbackCenter;
    [SerializeField] float spawnRadiusMin = 60f;
    [SerializeField] float spawnRadiusMax = 90f;
    [SerializeField] float groupSpread = 6f;

    [Header("Dawn")]
    [SerializeField] float despawnStagger = 3f;

    public int CurrentNight { get; private set; }
    public bool IsNight { get; private set; }
    public event Action<int> NightStarted;

    int _waveNight;
    int _spawnedGroups;
    bool _stateLoaded;

    void Awake()
    {
        Instance = this;
        foreach (EnemyEntry entry in enemies)
            if (entry != null) NetworkPrefabPool.Register(entry.prefab);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        DayNightManager dayNight = DayNightManager.Instance;
        if (dayNight == null || !dayNight.HasTime || !PhotonNetwork.InRoom) return;

        bool night = !dayNight.IsDay;
        int nightNumber = dayNight.DayIndex + 1;
        if (night && (!IsNight || CurrentNight != nightNumber))
        {
            CurrentNight = nightNumber;
            NightStarted?.Invoke(nightNumber);
        }
        IsNight = night;

        if (!PhotonNetwork.IsMasterClient)
        {
            _stateLoaded = false;
            return;
        }

        if (!_stateLoaded) LoadState();

        if (night) RunNight(dayNight, nightNumber);
        else DespawnLeftovers();
    }

    void LoadState()
    {
        _stateLoaded = true;
        var props = PhotonNetwork.CurrentRoom.CustomProperties;
        _waveNight = props.TryGetValue(WaveNightKey, out object n) && n is int night ? night : 0;
        _spawnedGroups = props.TryGetValue(WaveGroupsKey, out object g) && g is int groups ? groups : 0;
    }

    void RunNight(DayNightManager dayNight, int nightNumber)
    {
        if (_waveNight != nightNumber)
        {
            _waveNight = nightNumber;
            _spawnedGroups = 0;
        }

        float progress = Mathf.Repeat(dayNight.TimeOfDay - 0.75f, 1f) / 0.5f;
        float step = arrivalWindow / groupsPerNight;
        int due = Mathf.Min(groupsPerNight, 1 + Mathf.FloorToInt(progress / step));
        if (due <= _spawnedGroups) return;

        while (_spawnedGroups < due)
        {
            SpawnGroup(nightNumber, _spawnedGroups);
            _spawnedGroups++;
        }

        PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable
        {
            { WaveNightKey, _waveNight },
            { WaveGroupsKey, _spawnedGroups }
        });
    }

    void SpawnGroup(int night, int groupIndex)
    {
        List<EnemyEntry> unlocked = new List<EnemyEntry>();
        List<EnemyEntry> fresh = new List<EnemyEntry>();
        foreach (EnemyEntry entry in enemies)
        {
            if (entry == null || entry.prefab == null || entry.unlockNight > night) continue;
            unlocked.Add(entry);
            if (entry.unlockNight == night) fresh.Add(entry);
        }
        if (unlocked.Count == 0) return;

        int total = Mathf.Min(maxCount, baseCount + countPerNight * (night - 1));
        int count = total / groupsPerNight + (groupIndex < total % groupsPerNight ? 1 : 0);
        count = Mathf.Min(count, maxAlive - EnemyAI.Active.Count);
        if (count <= 0) return;

        Vector3 center = Center();
        Vector2 dir = Random.insideUnitCircle.normalized;
        if (dir.sqrMagnitude < 0.01f) dir = Vector2.right;
        Vector3 groupPos = center + new Vector3(dir.x, 0f, dir.y) * Random.Range(spawnRadiusMin, spawnRadiusMax);

        object[] data =
        {
            1f + healthPerNight * (night - 1),
            1f + damagePerNight * (night - 1),
            Mathf.Min(maxSpeedMultiplier, 1f + speedPerNight * (night - 1))
        };

        for (int i = 0; i < count; i++)
        {
            EnemyEntry entry = groupIndex == 0 && i < fresh.Count ? fresh[i] : Pick(unlocked);

            Vector2 offset = Random.insideUnitCircle * groupSpread;
            Vector3 pos = groupPos + new Vector3(offset.x, 0f, offset.y);
            if (!NavMesh.SamplePosition(pos, out NavMeshHit hit, 15f, NavMesh.AllAreas)) continue;

            Vector3 look = center - hit.position;
            look.y = 0f;
            Quaternion rot = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : Quaternion.identity;

            PhotonNetwork.InstantiateRoomObject(entry.prefab.name, hit.position, rot, 0, data);
        }
    }

    EnemyEntry Pick(List<EnemyEntry> options)
    {
        float total = 0f;
        foreach (EnemyEntry e in options) total += e.weight;
        float roll = Random.value * total;
        foreach (EnemyEntry e in options)
        {
            if (roll < e.weight) return e;
            roll -= e.weight;
        }
        return options[options.Count - 1];
    }

    void DespawnLeftovers()
    {
        for (int i = EnemyAI.Active.Count - 1; i >= 0; i--)
        {
            EnemyAI enemy = EnemyAI.Active[i];
            if (enemy != null && enemy.IsWaveEnemy && !enemy.DespawnScheduled)
                enemy.ScheduleDespawn(Random.Range(0f, despawnStagger));
        }
    }

    Vector3 Center()
    {
        if (GoldenBoulder.Instance != null) return GoldenBoulder.Instance.Position;
        return fallbackCenter != null ? fallbackCenter.position : transform.position;
    }
}
