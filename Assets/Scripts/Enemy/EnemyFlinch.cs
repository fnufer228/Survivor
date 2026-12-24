using UnityEngine;

public class EnemyFlinch : MonoBehaviour
{
    [SerializeField] Animator animator;
    [Tooltip("How hard a hit throws the upper body back")]
    [SerializeField] float power = 190f;
    [SerializeField] float stiffness = 210f;
    [SerializeField] float damping = 26f;
    [SerializeField] float maxAngle = 13f;
    [Tooltip("The head follows the body later by this much")]
    [SerializeField, Range(0f, 1f)] float headLag = 0.55f;

    Transform _spine;
    Transform _head;
    Vector3 _angle;
    Vector3 _speed;
    Vector3 _headAngle;
    Vector3 _headSpeed;

    void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator == null || !animator.isHuman) return;
        _spine = animator.GetBoneTransform(HumanBodyBones.Spine);
        _head = animator.GetBoneTransform(HumanBodyBones.Head);
    }

    public void Play(Vector3 away, float strength)
    {
        Vector3 axis = Vector3.Cross(Vector3.up, away);
        Vector3 twist = Vector3.up * Random.Range(-0.7f, 0.7f);
        _speed += (axis + twist) * power * strength;
        _headSpeed -= axis * power * strength * 0.5f;
    }

    void LateUpdate()
    {
        if (_spine == null) return;
        if (_angle.sqrMagnitude < 0.01f && _speed.sqrMagnitude < 1f && _headAngle.sqrMagnitude < 0.01f) return;

        float time = Mathf.Min(Time.deltaTime, 0.05f);
        const int Steps = 3;
        float step = time / Steps;
        for (int i = 0; i < Steps; i++)
        {
            _speed += (-stiffness * _angle - damping * _speed) * step;
            _angle = Vector3.ClampMagnitude(_angle + _speed * step, maxAngle);
            _headSpeed += (stiffness * (_angle * headLag - _headAngle) - damping * _headSpeed) * step;
            _headAngle = Vector3.ClampMagnitude(_headAngle + _headSpeed * step, maxAngle);
        }

        Turn(_spine, _angle);
        Turn(_head, _headAngle);
    }

    static void Turn(Transform bone, Vector3 angle)
    {
        float degrees = angle.magnitude;
        if (bone == null || degrees < 0.01f) return;
        bone.rotation = Quaternion.AngleAxis(degrees, angle / degrees) * bone.rotation;
    }
}
