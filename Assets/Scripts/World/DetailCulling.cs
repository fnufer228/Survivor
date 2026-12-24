using System.Collections.Generic;
using UnityEngine;

public class DetailCulling : MonoBehaviour
{
    [Tooltip("Child objects with this name are hidden far away")]
    [SerializeField] string detailName = "Foliage";
    [SerializeField] float distance = 170f;
    [SerializeField] float interval = 0.4f;

    readonly List<Renderer> _details = new List<Renderer>();
    float _nextCheck;

    void Start()
    {
        foreach (Renderer part in GetComponentsInChildren<Renderer>(true))
            if (part.name == detailName) _details.Add(part);
    }

    void Update()
    {
        if (Time.time < _nextCheck) return;
        _nextCheck = Time.time + interval;

        Camera view = Camera.main;
        if (view == null) return;
        Vector3 eye = view.transform.position;
        foreach (Renderer part in _details)
        {
            bool near = part.bounds.SqrDistance(eye) < distance * distance;
            if (part.enabled != near) part.enabled = near;
        }
    }
}
