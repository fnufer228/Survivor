using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class FarForest : MonoBehaviour
{
    [System.Serializable]
    public class Shape
    {
        public ResourceType type;
        [Tooltip("Very simple tree with the pivot at the roots")]
        public Mesh mesh;
        [Tooltip("The real tree disappears here at normal size")]
        public float from = 260f;
    }

    const int BatchSize = 450;

    [SerializeField] Shape[] shapes;
    [SerializeField] Material material;
    [SerializeField] float interval = 0.5f;

    readonly List<Matrix4x4[]>[] _ready = new List<Matrix4x4[]>[16];
    readonly List<Matrix4x4> _batch = new List<Matrix4x4>(BatchSize);
    readonly Dictionary<ResourceType, List<ResourceNode>> _trees = new Dictionary<ResourceType, List<ResourceNode>>();
    float _next;
    bool _collected;

    void Update()
    {
        ResourceManager resources = ResourceManager.Instance;
        Camera view = Camera.main;
        if (resources == null || !resources.IsGenerated || view == null) return;
        if (!_collected) Collect(resources);

        if (Time.time >= _next)
        {
            _next = Time.time + interval;
            Rebuild(view.transform.position);
        }
        Draw(view.transform.position);
    }

    void Collect(ResourceManager resources)
    {
        _collected = true;
        foreach (Shape shape in shapes) _trees[shape.type] = new List<ResourceNode>();
        foreach (ResourceNode node in resources.Nodes)
            if (node != null && _trees.TryGetValue(node.Type, out List<ResourceNode> list)) list.Add(node);
    }

    void Rebuild(Vector3 eye)
    {
        for (int i = 0; i < shapes.Length; i++)
        {
            if (_ready[i] == null) _ready[i] = new List<Matrix4x4[]>();
            _ready[i].Clear();
            _batch.Clear();
            float normal = shapes[i].type.prefab.transform.localScale.x;
            foreach (ResourceNode node in _trees[shapes[i].type])
            {
                if (node == null || !node.gameObject.activeSelf) continue;
                Transform tree = node.transform;
                float size = tree.localScale.x / normal;
                float from = shapes[i].from * size;
                if ((tree.position - eye).sqrMagnitude < from * from) continue;
                _batch.Add(tree.localToWorldMatrix);
                if (_batch.Count == BatchSize) Flush(i);
            }
            Flush(i);
        }
    }

    void Flush(int index)
    {
        if (_batch.Count == 0) return;
        _ready[index].Add(_batch.ToArray());
        _batch.Clear();
    }

    void Draw(Vector3 eye)
    {
        var settings = new RenderParams(material)
        {
            worldBounds = new Bounds(eye, new Vector3(4000f, 900f, 4000f)),
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false
        };
        for (int i = 0; i < shapes.Length; i++)
            if (_ready[i] != null)
                foreach (Matrix4x4[] batch in _ready[i]) Graphics.RenderMeshInstanced(settings, shapes[i].mesh, 0, batch);
    }
}
