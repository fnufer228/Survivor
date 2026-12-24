using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class BushWalker : MonoBehaviour
{
    [Tooltip("Speed inside a bush, as part of the normal speed")]
    [SerializeField, Range(0.1f, 1f)] float bushSpeed = 0.62f;
    [SerializeField] float checkInterval = 0.08f;
    [Tooltip("Seconds before the same bush shakes again")]
    [SerializeField] float shakePause = 0.55f;

    readonly Collider[] _near = new Collider[24];
    readonly Dictionary<ResourceNode, float> _shaken = new Dictionary<ResourceNode, float>();
    CharacterController _controller;
    ResourceNode _inside;
    float _depth;
    float _nextCheck;
    float _slow;
    Vector3 _last;

    public bool IsInBush => _inside != null;
    public float SpeedFactor => Mathf.Lerp(1f, bushSpeed, _slow);

    void Awake() => _controller = GetComponent<CharacterController>();

    void Update()
    {
        _slow = Mathf.MoveTowards(_slow, _inside != null ? Mathf.Clamp01(_depth * 3f) : 0f, 6f * Time.deltaTime);
        if (Time.time < _nextCheck) return;
        _nextCheck = Time.time + checkInterval;

        int count = BushField.Collect(transform.position, _near);
        for (int i = 0; i < count; i++) Physics.IgnoreCollision(_controller, _near[i], true);

        _inside = count > 0 ? BushField.Inside(transform.position, out _depth) : null;
        bool moved = (transform.position - _last).sqrMagnitude > 0.004f;
        _last = transform.position;
        if (_inside == null || !moved) return;
        if (_shaken.TryGetValue(_inside, out float until) && Time.time < until) return;
        if (_shaken.Count > 40) _shaken.Clear();
        _shaken[_inside] = Time.time + shakePause;
        _inside.Shiver();
    }
}