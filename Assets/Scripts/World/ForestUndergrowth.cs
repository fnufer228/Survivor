using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class ForestUndergrowth : MonoBehaviour
{
    [System.Serializable]
    public class Plant
    {
        public Mesh mesh;
        public Material[] materials;
        [Min(0f)] public float weight = 1f;
        public Vector2 scale = new Vector2(0.8f, 1.3f);
        [Tooltip("Can grow on the clearing where players start")]
        public bool onClearing;
    }

    class Cell
    {
        public Vector3 center;
        public List<Matrix4x4>[] plants;
    }

    const int BatchSize = 500;

    [SerializeField] Plant[] plants;
    [SerializeField] float cellSize = 8f;
    [SerializeField] int plantsPerCell = 16;
    [SerializeField] float viewRadius = 46f;
    [SerializeField] int cellsPerFrame = 3;
    [SerializeField] Vector3 clearingCenter = new Vector3(0f, 0f, 6f);
    [SerializeField] float clearingRadius = 17f;
    [SerializeField] LayerMask groundMask = 1 << 7;
    [SerializeField] float maxSlope = 35f;
    [SerializeField] float growthLine = 62f;
    [SerializeField] int seed = 7193;

    readonly Dictionary<Vector2Int, Cell> _cells = new Dictionary<Vector2Int, Cell>();
    readonly List<Vector2Int> _order = new List<Vector2Int>();
    readonly List<Vector2Int> _far = new List<Vector2Int>();
    List<Matrix4x4[]>[] _batches;
    Vector2Int _lastCell = new Vector2Int(int.MinValue, 0);
    bool _changed;

    void Start()
    {
        _batches = new List<Matrix4x4[]>[plants.Length];
        for (int i = 0; i < plants.Length; i++) _batches[i] = new List<Matrix4x4[]>();

        int reach = Mathf.CeilToInt(viewRadius / cellSize);
        for (int x = -reach; x <= reach; x++)
            for (int z = -reach; z <= reach; z++)
                if (new Vector2(x, z).magnitude * cellSize <= viewRadius) _order.Add(new Vector2Int(x, z));
        _order.Sort((a, b) => a.sqrMagnitude.CompareTo(b.sqrMagnitude));
    }

    void Update()
    {
        if (WeaponHotbar.Local == null) return;

        Vector3 viewer = WeaponHotbar.Local.transform.position;
        Vector2Int current = new Vector2Int(Mathf.FloorToInt(viewer.x / cellSize), Mathf.FloorToInt(viewer.z / cellSize));

        if (current != _lastCell)
        {
            _lastCell = current;
            RemoveFar(current);
        }

        int budget = cellsPerFrame;
        foreach (Vector2Int offset in _order)
        {
            if (budget == 0) break;
            Vector2Int key = current + offset;
            if (_cells.ContainsKey(key)) continue;
            _cells[key] = Grow(key);
            _changed = true;
            budget--;
        }

        if (_changed) Rebuild();
        Draw(viewer);
    }

    void RemoveFar(Vector2Int current)
    {
        _far.Clear();
        float limit = viewRadius / cellSize + 1.5f;
        foreach (Vector2Int key in _cells.Keys)
            if ((key - current).magnitude > limit) _far.Add(key);
        foreach (Vector2Int key in _far) _cells.Remove(key);
        if (_far.Count > 0) _changed = true;
    }

    Cell Grow(Vector2Int key)
    {
        var cell = new Cell { plants = new List<Matrix4x4>[plants.Length] };
        var rng = new System.Random(unchecked(seed + key.x * 73856093 ^ key.y * 19349663));
        float total = 0f;
        foreach (Plant plant in plants) total += plant.weight;

        for (int i = 0; i < plantsPerCell; i++)
        {
            float x = (key.x + (float)rng.NextDouble()) * cellSize;
            float z = (key.y + (float)rng.NextDouble()) * cellSize;
            float pick = (float)rng.NextDouble() * total;
            float turn = (float)rng.NextDouble() * 360f;
            float size = (float)rng.NextDouble();

            int index = 0;
            while (index < plants.Length - 1 && pick >= plants[index].weight) pick -= plants[index++].weight;
            Plant chosen = plants[index];

            if (!chosen.onClearing && new Vector2(x - clearingCenter.x, z - clearingCenter.z).magnitude < clearingRadius) continue;
            if (!Physics.Raycast(new Vector3(x, 200f, z), Vector3.down, out RaycastHit hit, 400f, groundMask, QueryTriggerInteraction.Ignore)) continue;
            if (Vector3.Angle(hit.normal, Vector3.up) > maxSlope || WaterBody.IsWet(hit.point) || WaterBody.IsBeach(hit.point)) continue;
            if (hit.point.y > growthLine - size * 16f) continue;

            Quaternion rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, hit.normal), 0.6f) * Quaternion.Euler(0f, turn, 0f);
            if (cell.plants[index] == null) cell.plants[index] = new List<Matrix4x4>();
            cell.plants[index].Add(Matrix4x4.TRS(hit.point, rotation, Vector3.one * Mathf.Lerp(chosen.scale.x, chosen.scale.y, size)));
        }
        return cell;
    }

    void Rebuild()
    {
        _changed = false;
        for (int i = 0; i < plants.Length; i++)
        {
            _batches[i].Clear();
            var batch = new List<Matrix4x4>(BatchSize);
            foreach (Cell cell in _cells.Values)
            {
                if (cell.plants[i] == null) continue;
                foreach (Matrix4x4 matrix in cell.plants[i])
                {
                    batch.Add(matrix);
                    if (batch.Count < BatchSize) continue;
                    _batches[i].Add(batch.ToArray());
                    batch.Clear();
                }
            }
            if (batch.Count > 0) _batches[i].Add(batch.ToArray());
        }
    }

    void Draw(Vector3 viewer)
    {
        var bounds = new Bounds(viewer, new Vector3(viewRadius * 2.5f, 60f, viewRadius * 2.5f));
        for (int i = 0; i < plants.Length; i++)
        {
            Plant plant = plants[i];
            if (plant.mesh == null) continue;

            int parts = Mathf.Min(plant.mesh.subMeshCount, plant.materials.Length);
            for (int part = 0; part < parts; part++)
            {
                var settings = new RenderParams(plant.materials[part])
                {
                    worldBounds = bounds,
                    receiveShadows = true,
                    shadowCastingMode = ShadowCastingMode.Off
                };
                foreach (Matrix4x4[] batch in _batches[i]) Graphics.RenderMeshInstanced(settings, plant.mesh, part, batch);
            }
        }
    }
}