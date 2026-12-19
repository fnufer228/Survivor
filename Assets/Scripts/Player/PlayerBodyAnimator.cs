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
    [SerializeField] float maxLookPitch = 70f;

    [Tooltip("Share of the pitch each bone takes. Spine, Chest, Neck, Head. The sum should be about 1")]
    [SerializeField] float[] pitchWeights = { 0.2f, 0.3f, 0.2f, 0.3f };

    [SerializeField] float speedSmoothing = 10f;

    public Animator Body => body;

    Vector3 lastPosition;
    float speed;
    float airTime;
    bool airborne;
    Transform[] pitchBones;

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
        if (body == null || cameraPivot == null || pitchBones == null) return;

        float pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, cameraPivot.localEulerAngles.x), -maxLookPitch, maxLookPitch);
        Vector3 axis = transform.right;

        for (int i = 0; i < pitchBones.Length && i < pitchWeights.Length; i++)
        {
            Transform bone = pitchBones[i];
            if (bone != null) bone.rotation = Quaternion.AngleAxis(pitch * pitchWeights[i], axis) * bone.rotation;
        }
    }

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting) stream.SendNext(airborne);
        else airborne = (bool)stream.ReceiveNext();
    }
}
