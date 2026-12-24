using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class EnemyBowString : MonoBehaviour
{
    static readonly int AttackState = Animator.StringToHash("Attack");

    [SerializeField] Animator animator;
    [SerializeField] Transform top;
    [SerializeField] Transform bottom;
    [SerializeField] Transform hand;
    [Tooltip("Part of the attack animation when the hand grabs the string")]
    [SerializeField, Range(0f, 1f)] float grabTime = 0.25f;
    [Tooltip("Part of the attack animation when the string is released")]
    [SerializeField, Range(0f, 1f)] float releaseTime = 0.7f;

    LineRenderer _line;

    void Awake()
    {
        _line = GetComponent<LineRenderer>();
        _line.positionCount = 3;
        _line.useWorldSpace = true;
    }

    void LateUpdate()
    {
        if (top == null || bottom == null) return;

        Vector3 middle = (top.position + bottom.position) * 0.5f;
        if (animator != null && hand != null)
        {
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            float time = state.normalizedTime;
            if (state.shortNameHash == AttackState && time >= grabTime && time < releaseTime) middle = hand.position;
        }

        _line.SetPosition(0, top.position);
        _line.SetPosition(1, middle);
        _line.SetPosition(2, bottom.position);
    }
}
