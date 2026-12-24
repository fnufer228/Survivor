using Photon.Pun;
using UnityEngine;

[RequireComponent(typeof(PhotonView))]
public class PlayerBodyAnimator : MonoBehaviourPun, IPunObservable
{
    static readonly int RunningId = Animator.StringToHash("IsRunning");
    static readonly int JumpId = Animator.StringToHash("Jump");

    [Tooltip("Animator of the full body model that other players see")]
    [SerializeField] Animator body;

    [Tooltip("Camera pivot that pitches up and down. Drives the head look")]
    [SerializeField] Transform cameraPivot;

    [SerializeField] PlayerMovement movement;

    [Tooltip("Horizontal speed above which the run animation plays")]
    [SerializeField] float runThreshold = 0.5f;

    [Tooltip("Time in the air before the jump animation plays, so small steps and slopes are ignored")]
    [SerializeField] float airTimeForJump = 0.15f;

    [Header("Look up and down")]
    [Tooltip("Camera pitch is clamped to this angle before bending the body")]
    [SerializeField] float maxLookPitch = 45f;

    [Tooltip("Share of the pitch each bone takes. Spine, Chest, Neck, Head. The sum should be about 1")]
    [SerializeField] float[] pitchWeights = { 0.2f, 0.3f, 0.2f, 0.3f };

    [SerializeField] float speedSmoothing = 10f;

    [Header("Crouch")]
    [Tooltip("How far the hips go down")]
    [SerializeField] float hipsDrop = 0.17f;
    [SerializeField] float hipsBack = 0.05f;
    [SerializeField] float crouchLean = 22f;

    public Animator Body => body;

    Vector3 lastPosition;
    float speed;
    float airTime;
    bool airborne;
    Transform[] pitchBones;
    Transform hips;
    Transform[] legs;

    void Awake()
    {
        if (movement == null) movement = GetComponent<PlayerMovement>();
        if (body == null) return;

        body.fireEvents = false;
        pitchBones = new[]
        {
            body.GetBoneTransform(HumanBodyBones.Spine),
            body.GetBoneTransform(HumanBodyBones.Chest),
            body.GetBoneTransform(HumanBodyBones.Neck),
            body.GetBoneTransform(HumanBodyBones.Head)
        };
        hips = body.GetBoneTransform(HumanBodyBones.Hips);
        legs = new[]
        {
            body.GetBoneTransform(HumanBodyBones.LeftUpperLeg), body.GetBoneTransform(HumanBodyBones.LeftLowerLeg), body.GetBoneTransform(HumanBodyBones.LeftFoot),
            body.GetBoneTransform(HumanBodyBones.RightUpperLeg), body.GetBoneTransform(HumanBodyBones.RightLowerLeg), body.GetBoneTransform(HumanBodyBones.RightFoot)
        };
    }

    void Start()
    {
        lastPosition = transform.position;
    }

    void Update()
    {
        if (body == null) return;

        Vector3 delta = transform.position - lastPosition;
        lastPosition = transform.position;
        delta.y = 0f;

        float current = Time.deltaTime > 0f ? delta.magnitude / Time.deltaTime : 0f;
        speed = Mathf.Lerp(speed, current, 1f - Mathf.Exp(-speedSmoothing * Time.deltaTime));

        if (photonView.IsMine && movement != null)
        {
            airTime = movement.IsGrounded ? 0f : airTime + Time.deltaTime;
            airborne = airTime >= airTimeForJump;
        }

        body.SetBool(RunningId, speed > runThreshold && !airborne);
        body.SetBool(JumpId, airborne);
    }

    void LateUpdate()
    {
        if (body == null || pitchBones == null) return;
        Crouch();
        if (cameraPivot == null) return;

        float pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, cameraPivot.localEulerAngles.x), -maxLookPitch, maxLookPitch);
        Vector3 axis = transform.right;

        for (int i = 0; i < pitchBones.Length && i < pitchWeights.Length; i++)
        {
            Transform bone = pitchBones[i];
            if (bone != null) bone.rotation = Quaternion.AngleAxis(pitch * pitchWeights[i], axis) * bone.rotation;
        }
    }

    void Crouch()
    {
        if (movement == null || hips == null || movement.CrouchAmount <= 0f) return;

        float amount = Mathf.SmoothStep(0f, 1f, movement.CrouchAmount);
        Vector3 leftFoot = legs[2].position;
        Vector3 rightFoot = legs[5].position;
        Quaternion leftTurn = legs[2].rotation;
        Quaternion rightTurn = legs[5].rotation;

        hips.position += (Vector3.down * hipsDrop - transform.forward * hipsBack) * amount;
        if (pitchBones[0] != null) pitchBones[0].rotation = Quaternion.AngleAxis(crouchLean * amount, transform.right) * pitchBones[0].rotation;
        if (pitchBones[3] != null) pitchBones[3].rotation = Quaternion.AngleAxis(-crouchLean * amount, transform.right) * pitchBones[3].rotation;

        BendLeg(legs[0], legs[1], legs[2], leftFoot, leftTurn);
        BendLeg(legs[3], legs[4], legs[5], rightFoot, rightTurn);
    }

    void BendLeg(Transform thigh, Transform shin, Transform foot, Vector3 target, Quaternion footTurn)
    {
        float upper = Vector3.Distance(thigh.position, shin.position);
        float lower = Vector3.Distance(shin.position, foot.position);
        Vector3 reach = target - thigh.position;
        float length = Mathf.Clamp(reach.magnitude, 0.01f, (upper + lower) * 0.999f);
        Vector3 direction = reach.normalized;
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, direction).normalized;

        float along = (upper * upper - lower * lower + length * length) / (2f * length);
        float bend = Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
        Vector3 knee = thigh.position + direction * along + forward * bend;

        thigh.rotation = Quaternion.FromToRotation(shin.position - thigh.position, knee - thigh.position) * thigh.rotation;
        shin.rotation = Quaternion.FromToRotation(foot.position - shin.position, target - shin.position) * shin.rotation;
        foot.rotation = footTurn;
    }

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            stream.SendNext(airborne);
            stream.SendNext(movement != null && movement.IsCrouching);
            return;
        }

        airborne = (bool)stream.ReceiveNext();
        bool crouching = (bool)stream.ReceiveNext();
        if (movement != null) movement.IsCrouching = crouching;
    }
}
