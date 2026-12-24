using System.Collections.Generic;
using UnityEngine;

public class AmbientSounds : MonoBehaviour
{
    [System.Serializable]
    public class Species
    {
        public string name;
        public AudioClip[] clips;
        public Vector2 pause = new Vector2(3f, 9f);
        public Vector2 pitch = new Vector2(0.96f, 1.04f);
        [Range(0f, 1f)] public float volume = 0.7f;
        public float range = 55f;
        [Min(0f)] public float weight = 1f;
    }

    class Singer
    {
        public AudioSource source;
        public Species species;
        public Vector3 perch;
        public bool active;
        public float until;
        public float nextSong;
        public float voice;
    }

    class Cricket
    {
        public AudioSource source;
        public bool active;
        public float until;
        public float level;
    }

    [Header("Birds sit in real trees")]
    [SerializeField] Species[] dayBirds;
    [SerializeField] Species[] nightBirds;
    [SerializeField] AudioClip[] wings;
    [Tooltip("How far from the player birds sit down")]
    [SerializeField] Vector2 perchDistance = new Vector2(12f, 42f);
    [Tooltip("Seconds a bird stays in one tree")]
    [SerializeField] Vector2 stay = new Vector2(20f, 60f);
    [Tooltip("Seconds of silence before another bird comes")]
    [SerializeField] Vector2 away = new Vector2(12f, 55f);
    [Tooltip("A bird flies away from players closer than this")]
    [SerializeField] float scareDistance = 6f;

    [Header("Far voices")]
    [SerializeField] Species wolf;
    [SerializeField] Species gull;
    [SerializeField] Species frog;

    [Header("Water")]
    [SerializeField] AudioClip stream;
    [SerializeField] float streamRange = 26f;
    [SerializeField, Range(0f, 1f)] float streamVolume = 0.6f;
    [SerializeField] AudioClip waves;
    [SerializeField] float wavesRange = 70f;
    [SerializeField, Range(0f, 1f)] float wavesVolume = 0.85f;

    [Header("Wind comes in gusts")]
    [SerializeField] AudioClip[] gusts;
    [SerializeField] AudioClip[] highGusts;
    [SerializeField] AudioClip[] rustles;
    [Tooltip("Seconds between gusts in the valley and on the peaks")]
    [SerializeField] Vector2 gustPauseLow = new Vector2(45f, 120f);
    [SerializeField] Vector2 gustPauseHigh = new Vector2(3f, 11f);
    [SerializeField] float rustleRange = 26f;

    [Header("Crickets")]
    [SerializeField] AudioClip crickets;
    [SerializeField] float cricketRange = 20f;

    [SerializeField, Range(0f, 1f)] float volume = 0.9f;
    [SerializeField] LayerMask groundMask = 1 << 7;

    float Loudness => volume * GameSettings.Nature;

    const int SingerCount = 4;
    const int CricketCount = 3;
    const float TreeSearch = 50f;

    readonly List<ResourceNode> _trees = new List<ResourceNode>();
    Singer[] _singers;
    Cricket[] _crickets;
    AudioSource _stream;
    AudioSource _waves;
    AudioSource _far;
    float _nextTrees;
    float _nextGust;
    float _nextWolf;
    float _nextGull;
    float _nextFrog;
    float _nextProbe;
    int _probe;
    float _shore = float.MaxValue;
    Vector3 _shorePoint;
    float _probeBest = float.MaxValue;
    Vector3 _probePoint;

    void Start()
    {
        _singers = new Singer[SingerCount];
        for (int i = 0; i < SingerCount; i++)
            _singers[i] = new Singer { source = Source("Bird " + (i + 1), 50f), until = Time.time + Random.Range(1f, 14f) * (i + 1) };

        _crickets = new Cricket[CricketCount];
        for (int i = 0; i < CricketCount; i++)
        {
            _crickets[i] = new Cricket { source = Source("Cricket " + (i + 1), cricketRange), until = Time.time + Random.Range(1f, 12f) };
            _crickets[i].source.clip = crickets;
            _crickets[i].source.loop = true;
        }

        _stream = Loop("Stream", stream, streamRange);
        _waves = Loop("Waves", waves, wavesRange);
        _far = Source("Far voice", 200f);
        _nextGust = Time.time + Random.Range(15f, 40f);
        _nextWolf = Time.time + Random.Range(15f, 40f);
    }

    AudioSource Source(string label, float range)
    {
        var child = new GameObject(label);
        child.transform.SetParent(transform, false);
        AudioSource source = child.AddComponent<AudioSource>();
        Sfx.Shape(source, range);
        return source;
    }

    AudioSource Loop(string label, AudioClip clip, float range)
    {
        AudioSource source = Source(label, range);
        source.clip = clip;
        source.loop = true;
        source.volume = 0f;
        return source;
    }

    void Update()
    {
        if (!Sfx.TryGetEars(out Vector3 ear)) return;

        DayNightManager time = DayNightManager.Instance;
        bool day = time == null || time.IsDay;
        if (Time.time >= _nextTrees) FindTrees(ear);
        ProbeShore(ear);

        foreach (Singer singer in _singers) Sing(singer, ear, day);
        foreach (Cricket cricket in _crickets) Chirp(cricket, ear, !day);
        Water(ear);
        Gust(ear);
        CallFromAfar(ear, day);
    }

    void FindTrees(Vector3 ear)
    {
        _nextTrees = Time.time + 2.5f;
        _trees.Clear();
        ResourceManager resources = ResourceManager.Instance;
        if (resources == null || !resources.IsGenerated) return;
        foreach (ResourceNode node in resources.Nodes)
        {
            if (node == null || node.Type == null || !node.Type.needsTool || !node.gameObject.activeSelf) continue;
            if (Flat(node.transform.position, ear) < TreeSearch) _trees.Add(node);
        }
    }

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    void Sing(Singer singer, Vector3 ear, bool day)
    {
        if (!singer.active)
        {
            if (Time.time >= singer.until) SitDown(singer, ear, day);
            return;
        }

        float distance = Vector3.Distance(singer.perch, ear);
        bool scared = distance < scareDistance;
        if (scared || distance > singer.species.range * 1.25f || Time.time >= singer.until && !singer.source.isPlaying)
        {
            if (scared)
            {
                singer.source.Stop();
                Sfx.Play(wings, singer.perch, 0.7f * Loudness, 24f, Random.Range(0.9f, 1.15f));
            }
            singer.active = false;
            singer.until = Time.time + Random.Range(away.x, away.y);
            return;
        }

        if (Time.time < singer.nextSong || singer.source.isPlaying) return;
        AudioClip clip = singer.species.clips[Random.Range(0, singer.species.clips.Length)];
        singer.source.clip = clip;
        singer.source.pitch = singer.voice * Random.Range(0.985f, 1.015f);
        singer.source.volume = singer.species.volume * Loudness * Random.Range(0.8f, 1f);
        singer.source.Play();
        singer.nextSong = Time.time + clip.length + Random.Range(singer.species.pause.x, singer.species.pause.y);
    }

    void SitDown(Singer singer, Vector3 ear, bool day)
    {
        singer.until = Time.time + Random.Range(3f, 7f);
        Species species = Pick(day ? dayBirds : nightBirds);
        if (species == null || _trees.Count == 0) return;

        for (int i = 0; i < 12; i++)
        {
            ResourceNode tree = _trees[Random.Range(0, _trees.Count)];
            float distance = Flat(tree.transform.position, ear);
            if (distance < perchDistance.x || distance > perchDistance.y || IsTaken(tree.transform.position)) continue;

            singer.species = species;
            singer.perch = tree.transform.position + Vector3.up * (Random.Range(2.6f, 4.2f) * tree.transform.localScale.y);
            singer.source.transform.position = singer.perch;
            Sfx.Shape(singer.source, species.range);
            singer.voice = Random.Range(species.pitch.x, species.pitch.y);
            singer.active = true;
            singer.nextSong = Time.time + Random.Range(0.5f, 3f);
            singer.until = Time.time + Random.Range(stay.x, stay.y);
            return;
        }
    }

    bool IsTaken(Vector3 tree)
    {
        foreach (Singer singer in _singers)
            if (singer.active && Flat(singer.perch, tree) < 10f) return true;
        return false;
    }

    static Species Pick(Species[] list)
    {
        if (list == null) return null;
        float total = 0f;
        foreach (Species species in list) total += species.weight;
        float pick = Random.value * total;
        foreach (Species species in list)
        {
            pick -= species.weight;
            if (pick <= 0f && species.clips.Length > 0) return species;
        }
        return null;
    }

    void Chirp(Cricket cricket, Vector3 ear, bool night)
    {
        AudioSource source = cricket.source;
        float distance = Vector3.Distance(source.transform.position, ear);
        if (cricket.active && (!night || Time.time >= cricket.until || distance < 2.5f || distance > cricketRange * 1.2f))
        {
            if (distance < 2.5f) cricket.level = 0f;
            cricket.active = false;
            cricket.until = Time.time + Random.Range(7f, 26f);
        }
        else if (!cricket.active && night && Time.time >= cricket.until && !source.isPlaying)
        {
            cricket.until = Time.time + 3f;
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float gap = Random.Range(6f, cricketRange * 0.8f);
            Vector3 from = ear + new Vector3(Mathf.Cos(angle) * gap, 12f, Mathf.Sin(angle) * gap);
            if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, 40f, groundMask, QueryTriggerInteraction.Ignore)
                && !WaterBody.IsWet(hit.point) && SurfaceProbe.Read(hit) == Surface.Grass && crickets != null)
            {
                cricket.active = true;
                cricket.until = Time.time + Random.Range(9f, 24f);
                source.transform.position = hit.point + Vector3.up * 0.2f;
                source.pitch = Random.Range(0.9f, 1.1f);
                source.time = Random.Range(0f, crickets.length * 0.9f);
                source.Play();
            }
        }

        cricket.level = Mathf.MoveTowards(cricket.level, cricket.active ? 1f : 0f, Time.deltaTime / 1.5f);
        source.volume = cricket.level * 0.38f * Loudness;
        if (!cricket.active && cricket.level <= 0f && source.isPlaying) source.Stop();
    }

    void Water(Vector3 ear)
    {
        bool river = WaterBody.TryGetNearest(ear, out Vector3 bank, out float distance) && distance < streamRange;
        Flow(_stream, river, bank, streamVolume);
        Flow(_waves, _shore < wavesRange, _shorePoint, wavesVolume);
    }

    void Flow(AudioSource source, bool near, Vector3 point, float loudness)
    {
        if (near)
        {
            source.transform.position = source.isPlaying ? Vector3.MoveTowards(source.transform.position, point, 25f * Time.deltaTime) : point;
            if (!source.isPlaying && source.clip != null)
            {
                source.time = Random.Range(0f, source.clip.length * 0.9f);
                source.Play();
            }
        }
        source.volume = Mathf.MoveTowards(source.volume, near ? loudness * Loudness : 0f, Time.deltaTime * 0.6f);
        if (!near && source.isPlaying && source.volume <= 0f) source.Stop();
    }

    void Gust(Vector3 ear)
    {
        float height = Wind.Altitude;
        Vector2 pause = Vector2.Lerp(gustPauseLow, gustPauseHigh, Mathf.Sqrt(height));
        _nextGust = Mathf.Min(_nextGust, Time.time + 10f + pause.y);
        if (Time.time < _nextGust) return;
        AudioClip[] clips = Random.value < height * 1.4f - 0.2f ? highGusts : gusts;
        float length = clips != null && clips.Length > 0 ? clips[0].length : 8f;
        _nextGust = Time.time + length + Random.Range(pause.x, pause.y);
        if (clips == null || clips.Length == 0) return;

        Wind.Blow(length);
        Sfx.Play(clips, ear - Wind.Direction * 9f + Vector3.up * 5f, Mathf.Lerp(0.45f, 1f, height) * Loudness, 60f, Random.Range(0.92f, 1.08f));

        int leaves = 0;
        for (int i = 0; i < 20 && leaves < 3 && _trees.Count > 0; i++)
        {
            Vector3 tree = _trees[Random.Range(0, _trees.Count)].transform.position;
            if (Flat(tree, ear) > rustleRange * 0.7f) continue;
            float later = Mathf.Max(0f, 1.5f + Vector3.Dot(tree - ear, Wind.Direction) * 0.08f);
            Sfx.Play(rustles, tree + Vector3.up * 3f, 0.7f * Loudness, rustleRange, Random.Range(0.9f, 1.1f), later);
            leaves++;
        }
    }

    void CallFromAfar(Vector3 ear, bool day)
    {
        if (day && Time.time >= _nextGull)
        {
            _nextGull = Time.time + Random.Range(gull.pause.x, gull.pause.y);
            if (_shore < gull.range * 0.8f) Shout(gull, _shorePoint + new Vector3(Random.Range(-22f, 22f), Random.Range(6f, 14f), Random.Range(-22f, 22f)));
        }

        if (!day && Time.time >= _nextWolf)
        {
            _nextWolf = Time.time + Random.Range(wolf.pause.x, wolf.pause.y);
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float gap = Random.Range(0.35f, 0.7f) * wolf.range;
            Shout(wolf, ear + new Vector3(Mathf.Cos(angle) * gap, 6f, Mathf.Sin(angle) * gap));
        }

        if (!day && Time.time >= _nextFrog)
        {
            _nextFrog = Time.time + Random.Range(frog.pause.x, frog.pause.y);
            if (WaterBody.TryGetStill(ear, frog.range, out Vector3 bog)) Shout(frog, bog);
        }
    }

    void Shout(Species species, Vector3 point)
    {
        if (species.clips == null || species.clips.Length == 0) return;
        if (species.range <= 100f)
        {
            Sfx.Play(species.clips, point, species.volume * Loudness, species.range, Random.Range(species.pitch.x, species.pitch.y));
            return;
        }
        if (_far.isPlaying) return;
        Sfx.Shape(_far, species.range);
        _far.transform.position = point;
        _far.clip = species.clips[Random.Range(0, species.clips.Length)];
        _far.pitch = Random.Range(species.pitch.x, species.pitch.y);
        _far.volume = species.volume * Loudness;
        _far.Play();
    }

    void ProbeShore(Vector3 ear)
    {
        if (Time.time < _nextProbe) return;
        _nextProbe = Time.time + 0.05f;

        if (WaterBody.HasOcean && ear.y < WaterBody.OceanLevel + wavesRange)
        {
            float angle = _probe * Mathf.PI * 2f / 20f;
            Vector3 way = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            float dry = 0f;
            for (float step = 2f; step < Mathf.Min(wavesRange, _probeBest); step *= 1.35f)
            {
                if (!IsSea(ear, way * step))
                {
                    dry = step;
                    continue;
                }
                float wet = step;
                for (int i = 0; i < 4; i++)
                {
                    float middle = (dry + wet) * 0.5f;
                    if (IsSea(ear, way * middle)) wet = middle;
                    else dry = middle;
                }
                if (wet >= _probeBest) break;
                _probeBest = wet;
                _probePoint = new Vector3(ear.x + way.x * wet, WaterBody.OceanLevel, ear.z + way.z * wet);
                break;
            }
        }

        if (++_probe < 20) return;
        _probe = 0;
        _shore = _probeBest;
        if (_probeBest < float.MaxValue) _shorePoint = _probePoint;
        _probeBest = float.MaxValue;
    }

    bool IsSea(Vector3 ear, Vector3 offset)
    {
        Vector3 from = ear + offset;
        from.y = 400f;
        return Physics.Raycast(from, Vector3.down, out RaycastHit hit, 600f, groundMask, QueryTriggerInteraction.Ignore) && hit.point.y <= WaterBody.OceanLevel && !WaterBody.IsInland(hit.point);
    }
}