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
        [Tooltip("Limit of this enemy in one wave. 0 means no limit")]
        [Min(0)] public int maxPerWave = 0;
    }

    [Serializable]
    public class SpecialNight
    {
        public string title = "";
        public string subtitle = "";
        public Color color = Color.white;
        [Min(1)] public int firstNight = 5;
        [Tooltip("Repeats every N nights. 0 means only once")]
        [Min(0)] public int interval = 5;
        [Min(0.1f)] public float countMultiplier = 1f;
        [Tooltip("This enemy comes much more often on this night")]
        public GameObject favored;
        [Min(1f)] public float favoredWeight = 5f;
        [Tooltip("Comes with the last wave")]
        public GameObject boss;
        [Tooltip("One more boss every N nights after the first one. 0 means always one")]
        [Min(0)] public int extraBossEvery = 10;

        public bool Matches(int night)
        {
            if (night < firstNight) return false;
            return interval > 0 ? (night - firstNight) % interval == 0 : night == firstNight;
        }

        public int BossCount(int night)
        {
            if (boss == null) return 0;
            return extraBossEvery > 0 ? 1 + (night - firstNight) / extraBossEvery : 1;
        }
    }

    public const string WaveNightKey = "waveNight";
    public const string WaveGroupsKey = "waveGroups";
    public const string WaveSpawnedKey = "waveSpawned";

    public static EnemyWaveManager Instance { get; private set; }

    [SerializeField] EnemyEntry[] enemies;
    [Tooltip("The first matching entry is used")]
    [SerializeField] SpecialNight[] specialNights;

    [Header("Count")]
    [SerializeField] int baseCount = 4;
    [SerializeField] int countPerNight = 2;
    [Tooltip("Limit of enemies for the whole night")]
    [SerializeField] int maxCount = 30;
    [Tooltip("Limit of living enemies. New ones wait until there is room")]
    [SerializeField] int maxAlive = 40;
    [Tooltip("Extra part of the enemies for every player after the first one")]
    [SerializeField, Min(0f)] float countPerExtraPlayer = 0.4f;

    [Header("Waves")]
    [Tooltip("Waves on the first night")]
    [SerializeField, Min(1)] int groupsPerNight = 3;
    [Tooltip("One more wave every N nights. 0 keeps the number the same")]
    [SerializeField, Min(0)] int nightsPerExtraGroup = 3;
    [SerializeField, Min(1)] int maxGroups = 6;
    [Tooltip("How much bigger every next wave of the night is")]
    [SerializeField, Min(0f)] float groupGrowth = 0.25f;
    [Tooltip("Part of the night (0-1) during which all groups arrive")]
    [SerializeField, Range(0.05f, 1f)] float arrivalWindow = 0.6f;
    [Tooltip("The next wave comes early, this many seconds after the last enemy dies. 0 turns it off")]
    [SerializeField, Min(0f)] float earlyWaveDelay = 6f;
    [Tooltip("Seconds between enemies of one wave")]
    [SerializeField, Min(0f)] float spawnInterval = 0.35f;
    [Tooltip("From this night every wave comes from two sides")]
    [SerializeField, Min(1)] int twoSidesFromNight = 4;

    [Header("Scaling per night")]
    [SerializeField] float healthPerNight = 0.25f;
    [SerializeField, Min(1f)] float maxHealthMultiplier = 3.5f;
    [SerializeField] float damagePerNight = 0.15f;
    [SerializeField, Min(1f)] float maxDamageMultiplier = 2.5f;
    [SerializeField] float speedPerNight = 0.04f;
    [SerializeField] float maxSpeedMultiplier = 1.4f;

    [Header("Spawn")]
    [Tooltip("Used when there is no golden boulder in the scene")]
    [SerializeField] Transform fallbackCenter;
    [SerializeField] float spawnRadiusMin = 60f;
    [SerializeField] float spawnRadiusMax = 90f;
    [SerializeField] float groupSpread = 6f;
    [SerializeField] LayerMask groundMask = 1 << 7;

    public int CurrentNight { get; private set; }
    public bool IsNight { get; private set; }
    public int CurrentWave { get; private set; }
    public int TotalWaves => GroupCount(Mathf.Max(1, CurrentNight));
    public event Action<int> NightStarted;
    public event Action<int, int> WaveStarted;
    public event Action<int> NightEnded;

    readonly List<List<GameObject>> _plan = new List<List<GameObject>>();
    int _planNight;
    int _waveNight;
    int _spawnedGroups;
    int _spawnedInGroup;
    int _announcedNight;
    int _announcedWave;
    float _nextSpawn;
    float _clearedAt = -1f;
    Vector2 _direction;
    bool _directionReady;
    bool _stateLoaded;

    void Awake()
    {
        Instance = this;
        foreach (EnemyEntry entry in enemies)
            if (entry != null) NetworkPrefabPool.Register(entry.prefab);
        if (specialNights == null) return;
        foreach (SpecialNight special in specialNights)
            if (special != null) NetworkPrefabPool.Register(special.boss);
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
        int nightNumber = dayNight.DayIndex + (night ? 1 : 0);
        bool started = night && (!IsNight || CurrentNight != nightNumber);
        bool ended = !night && IsNight;
        CurrentNight = nightNumber;
        IsNight = night;
        if (started) NightStarted?.Invoke(nightNumber);
        if (ended) NightEnded?.Invoke(nightNumber);

        if (PhotonNetwork.IsMasterClient)
        {
            if (!_stateLoaded) LoadState();
            if (night) RunNight(dayNight, nightNumber);
        }
        else
        {
            _stateLoaded = false;
        }

        UpdateWaveNumber(night, nightNumber);
    }

    void UpdateWaveNumber(bool night, int nightNumber)
    {
        int wave = 0;
        if (night)
        {
            if (PhotonNetwork.IsMasterClient) wave = _spawnedGroups;
            else if (ReadInt(WaveNightKey) == nightNumber) wave = ReadInt(WaveGroupsKey);
        }

        CurrentWave = wave;
        if (_announcedNight != nightNumber)
        {
            _announcedNight = nightNumber;
            _announcedWave = 0;
        }
        if (wave <= _announcedWave) return;
        _announcedWave = wave;
        WaveStarted?.Invoke(wave, TotalWaves);
    }

    static int ReadInt(string key)
    {
        return PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(key, out object value) && value is int number ? number : 0;
    }

    void LoadState()
    {
        _stateLoaded = true;
        _planNight = 0;
        _directionReady = false;
        _clearedAt = -1f;
        _waveNight = ReadInt(WaveNightKey);
        _spawnedGroups = ReadInt(WaveGroupsKey);
        _spawnedInGroup = ReadInt(WaveSpawnedKey);
    }

    void SaveState()
    {
        PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable
        {
            { WaveNightKey, _waveNight },
            { WaveGroupsKey, _spawnedGroups },
            { WaveSpawnedKey, _spawnedInGroup }
        });
    }

    void RunNight(DayNightManager dayNight, int nightNumber)
    {
        if (_waveNight != nightNumber)
        {
            _waveNight = nightNumber;
            _spawnedGroups = 0;
            _spawnedInGroup = 0;
            _clearedAt = -1f;
        }

        if (_planNight != nightNumber)
        {
            _planNight = nightNumber;
            int players = PhotonNetwork.CurrentRoom.PlayerCount;
            _plan.Clear();
            _plan.AddRange(BuildPlan(nightNumber, players, RoomSeed()));
        }

        bool groupDone = _spawnedGroups == 0 || _spawnedInGroup >= _plan[_spawnedGroups - 1].Count;
        if (groupDone)
        {
            if (_spawnedGroups >= _plan.Count || !NextGroupReady(dayNight)) return;
            _spawnedGroups++;
            _spawnedInGroup = 0;
            _directionReady = false;
            _nextSpawn = 0f;
            SaveState();
        }

        List<GameObject> group = _plan[_spawnedGroups - 1];
        if (_spawnedInGroup >= group.Count || Time.time < _nextSpawn || EnemyAI.Active.Count >= maxAlive) return;

        _nextSpawn = Time.time + spawnInterval;
        Spawn(group[_spawnedInGroup], nightNumber, _spawnedInGroup);
        _spawnedInGroup++;
        SaveState();
    }

    bool NextGroupReady(DayNightManager dayNight)
    {
        float step = arrivalWindow / _plan.Count;
        if (dayNight.NightProgress >= step * _spawnedGroups) return true;

        if (earlyWaveDelay <= 0f || EnemyAI.Active.Count > 0)
        {
            _clearedAt = -1f;
            return false;
        }
        if (_clearedAt < 0f) _clearedAt = Time.time;
        if (Time.time - _clearedAt < earlyWaveDelay) return false;
        _clearedAt = -1f;
        return true;
    }

    static int RoomSeed()
    {
        return PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(DayNightManager.StartTimeKey, out object value) && value is double start
            ? (int)(Math.Abs(start * 100d) % 1000000d)
            : 0;
    }

    public int GroupCount(int night)
    {
        int extra = nightsPerExtraGroup > 0 ? (night - 1) / nightsPerExtraGroup : 0;
        return Mathf.Clamp(groupsPerNight + extra, 1, Mathf.Max(groupsPerNight, maxGroups));
    }

    public SpecialNight GetSpecial(int night)
    {
        if (specialNights == null) return null;
        foreach (SpecialNight special in specialNights)
            if (special != null && special.Matches(night)) return special;
        return null;
    }

    public int EnemyCount(int night, int players)
    {
        float count = baseCount + countPerNight * (night - 1);
        SpecialNight special = GetSpecial(night);
        if (special != null) count *= special.countMultiplier;
        count *= 1f + countPerExtraPlayer * Mathf.Max(0, players - 1);
        return Mathf.Clamp(Mathf.RoundToInt(count), 1, maxCount);
    }

    public float HealthMultiplier(int night) => Mathf.Min(maxHealthMultiplier, 1f + healthPerNight * (night - 1));
    public float DamageMultiplier(int night) => Mathf.Min(maxDamageMultiplier, 1f + damagePerNight * (night - 1));
    public float SpeedMultiplier(int night) => Mathf.Min(maxSpeedMultiplier, 1f + speedPerNight * (night - 1));

    public List<List<GameObject>> BuildPlan(int night, int players, int seed)
    {
        System.Random random = new System.Random(seed + night * 7919);
        SpecialNight special = GetSpecial(night);
        int groups = GroupCount(night);
        int total = Mathf.Max(groups, EnemyCount(night, players));

        List<EnemyEntry> unlocked = new List<EnemyEntry>();
        List<EnemyEntry> fresh = new List<EnemyEntry>();
        foreach (EnemyEntry entry in enemies)
        {
            if (entry == null || entry.prefab == null || entry.unlockNight > night) continue;
            unlocked.Add(entry);
            if (entry.unlockNight == night) fresh.Add(entry);
        }

        List<List<GameObject>> plan = new List<List<GameObject>>();
        float weightSum = 0f;
        for (int i = 0; i < groups; i++) weightSum += 1f + groupGrowth * i;

        int planned = 0;
        float share = 0f;
        for (int i = 0; i < groups; i++)
        {
            share += (1f + groupGrowth * i) / weightSum;
            int until = i == groups - 1 ? total : Mathf.RoundToInt(total * share);
            int count = Mathf.Max(1, until - planned);
            planned += count;

            List<GameObject> group = new List<GameObject>();
            Dictionary<EnemyEntry, int> used = new Dictionary<EnemyEntry, int>();

            if (i == groups - 1 && special != null)
                for (int b = 0; b < special.BossCount(night); b++) group.Add(special.boss);

            if (unlocked.Count > 0)
            {
                for (int k = 0; k < count; k++)
                {
                    EnemyEntry entry = k < fresh.Count && (i == 0 || i == groups - 1) ? fresh[k] : Pick(unlocked, used, special, random);
                    used.TryGetValue(entry, out int already);
                    used[entry] = already + 1;
                    group.Add(entry.prefab);
                }
            }
            plan.Add(group);
        }
        return plan;
    }

    static EnemyEntry Pick(List<EnemyEntry> options, Dictionary<EnemyEntry, int> used, SpecialNight special, System.Random random)
    {
        float total = 0f;
        foreach (EnemyEntry entry in options) total += Weight(entry, used, special);
        if (total <= 0f) return options[0];

        float roll = (float)random.NextDouble() * total;
        EnemyEntry last = options[0];
        foreach (EnemyEntry entry in options)
        {
            float weight = Weight(entry, used, special);
            if (weight <= 0f) continue;
            last = entry;
            if (roll < weight) return entry;
            roll -= weight;
        }
        return last;
    }

    static float Weight(EnemyEntry entry, Dictionary<EnemyEntry, int> used, SpecialNight special)
    {
        bool favored = special != null && special.favored == entry.prefab;
        int limit = favored ? entry.maxPerWave * 2 : entry.maxPerWave;
        if (limit > 0 && used.TryGetValue(entry, out int count) && count >= limit) return 0f;
        return favored ? entry.weight * special.favoredWeight : entry.weight;
    }

    void Spawn(GameObject prefab, int night, int index)
    {
        if (!_directionReady)
        {
            _directionReady = true;
            float angle = Random.Range(0f, Mathf.PI * 2f);
            _direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(spawnRadiusMin, spawnRadiusMax);
        }

        Vector2 side = night >= twoSidesFromNight && index % 2 == 1 ? -_direction : _direction;
        Vector3 center = Center();
        for (int attempt = 0; attempt < 6; attempt++)
        {
            Vector2 offset = Random.insideUnitCircle * groupSpread;
            Vector3 position = center + new Vector3(side.x + offset.x, 0f, side.y + offset.y);
            if (Physics.Raycast(position + Vector3.up * 200f, Vector3.down, out RaycastHit ground, 400f, groundMask, QueryTriggerInteraction.Ignore)) position = ground.point;
            if (!NavMesh.SamplePosition(position, out NavMeshHit hit, 15f, NavMesh.AllAreas))
            {
                side = Quaternion.Euler(0f, 0f, 60f) * side;
                continue;
            }

            Vector3 look = center - hit.position;
            look.y = 0f;
            Quaternion rotation = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : Quaternion.identity;
            object[] data = { HealthMultiplier(night), DamageMultiplier(night), SpeedMultiplier(night) };
            PhotonNetwork.InstantiateRoomObject(prefab.name, hit.position, rotation, 0, data);
            return;
        }
    }

    Vector3 Center()
    {
        if (GoldenBoulder.Instance != null) return GoldenBoulder.Instance.Position;
        return fallbackCenter != null ? fallbackCenter.position : transform.position;
    }
}
