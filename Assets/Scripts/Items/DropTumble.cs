using System.Collections;
using UnityEngine;

public class DropTumble : MonoBehaviour
{
    const float MinTime = 0.7f;
    const float MaxTime = 7f;
    const float BrakeTime = 4f;
    const float BrakeForce = 3f;
    const float FreeDistance = 2.5f;
    const float FarBrakeForce = 14f;
    const float RestTime = 0.3f;
    const float RestSpeed = 0.12f;
    const float RestSpin = 0.5f;
    const float SyncTime = 0.25f;

    DroppedItem _item;
    Rigidbody _body;
    LayerMask _ground;
    Vector3 _origin;
    float _time;
    float _resting;
    bool _addedBody;

    public void Begin(DroppedItem item, Vector3 velocity, Vector3 spin, LayerMask ground)
    {
        _item = item;
        _ground = ground;
        _origin = transform.position;
        _addedBody = !TryGetComponent(out _body);
        if (_addedBody) _body = gameObject.AddComponent<Rigidbody>();

        _body.isKinematic = false;
        _body.useGravity = true;
        _body.linearDamping = item.Type.airDrag;
        _body.angularDamping = item.Type.spinDrag;
        _body.maxAngularVelocity = 15f;
        _body.maxDepenetrationVelocity = 1.2f;
        _body.interpolation = RigidbodyInterpolation.Interpolate;
        _body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        _body.excludeLayers = LayerMask.GetMask("Player", "PickUp", "Enemy", "Weapon");
        _body.linearVelocity = velocity;
        _body.angularVelocity = spin;
    }

    void FixedUpdate()
    {
        if (_body == null) return;

        _time += Time.fixedDeltaTime;
        if (_time > BrakeTime)
        {
            _body.linearDamping += BrakeForce * Time.fixedDeltaTime;
            _body.angularDamping += BrakeForce * Time.fixedDeltaTime;
        }
        Vector3 passed = transform.position - _origin;
        passed.y = 0f;
        if (passed.magnitude > FreeDistance)
        {
            _body.linearDamping += FarBrakeForce * Time.fixedDeltaTime;
            _body.angularDamping += FarBrakeForce * Time.fixedDeltaTime;
        }
        bool slow = _body.linearVelocity.magnitude < RestSpeed && _body.angularVelocity.magnitude < RestSpin;
        _resting = slow ? _resting + Time.fixedDeltaTime : 0f;

        bool fellThrough = transform.position.y < _origin.y - 25f;
        if (!fellThrough && _time < MaxTime && (_time < MinTime || _resting < RestTime)) return;

        Freeze();
        if (fellThrough || !IsOnGround()) PutOnGround(fellThrough ? _origin : transform.position);
        if (DropManager.Instance != null) DropManager.Instance.Settle(_item);
        Destroy(this);
    }

    public void MoveTo(Vector3 position, Quaternion rotation)
    {
        Freeze();
        StopAllCoroutines();
        StartCoroutine(Glide(position, rotation));
    }

    IEnumerator Glide(Vector3 position, Quaternion rotation)
    {
        Vector3 fromPosition = transform.position;
        Quaternion fromRotation = transform.rotation;
        for (float t = 0f; t < SyncTime; t += Time.deltaTime)
        {
            float blend = Mathf.SmoothStep(0f, 1f, t / SyncTime);
            transform.SetPositionAndRotation(Vector3.Lerp(fromPosition, position, blend), Quaternion.Slerp(fromRotation, rotation, blend));
            yield return null;
        }
        transform.SetPositionAndRotation(position, rotation);
        Destroy(this);
    }

    void Freeze()
    {
        if (_body == null) return;
        _body.linearVelocity = Vector3.zero;
        _body.angularVelocity = Vector3.zero;
        _body.interpolation = RigidbodyInterpolation.None;
        _body.collisionDetectionMode = CollisionDetectionMode.Discrete;
        _body.isKinematic = true;
        if (_addedBody) Destroy(_body);
        _body = null;
    }

    bool IsOnGround() => Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, 1.6f, _ground, QueryTriggerInteraction.Ignore);

    void PutOnGround(Vector3 from)
    {
        if (Physics.Raycast(from + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 100f, _ground, QueryTriggerInteraction.Ignore))
            transform.position = hit.point;
    }
}