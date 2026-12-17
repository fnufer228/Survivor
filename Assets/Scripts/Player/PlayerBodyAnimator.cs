using Photon.Pun;
using UnityEngine;

[RequireComponent(typeof(PhotonView))]
public class PlayerBodyAnimator : MonoBehaviourPun, IPunObservable
{
    static readonly int RunningId = Animator.StringToHash("IsRunning");
    static readonly int JumpId = Animator.StringToHash("Jump");
    static readonly int PitchId = Animator.StringToHash("LookPitch");

    [Tooltip("Animator of the full body model that other players see")]
    [SerializeField] Animator body;

    [Tooltip("Camera pivot that pitches up and down. Drives the head look")]
    [SerializeField] Transform cameraPivot;

    [SerializeField] PlayerMovement movement;

    [Tooltip("Horizontal speed above which the run animation plays")]
    [SerializeField] float runThreshold = 0.5f;

    [Tooltip("Time in the air before the jump animation plays, so small steps and slopes are ignored")]
    [SerializeField] float airTimeForJump = 0.15f;

    [Tooltip("Camera pitch that maps to LookPitch = 1 or -1")]
    [SerializeField] float maxLookPitch = 80f;

    [SerializeField] float speedSmoothing = 10f;

    public Animator Body => body;

    Vector3 lastPosition;
    float speed;
    float airTime;
    bool airborne;

    void Awake()
    {
        if (movement == null) movement = GetComponent<PlayerMovement>();
        if (body != null) body.fireEvents = false;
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

        if (cameraPivot != null)
        {
            float pitch = Mathf.DeltaAngle(0f, cameraPivot.localEulerAngles.x);
            body.SetFloat(PitchId, Mathf.Clamp(pitch / maxLookPitch, -1f, 1f));
        }
    }

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting) stream.SendNext(airborne);
        else airborne = (bool)stream.ReceiveNext();
    }
}
