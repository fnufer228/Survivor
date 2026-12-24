using Photon.Pun;
using UnityEngine;
using UnityEngine.Serialization;

[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(PhotonView))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Camera")]
    [Tooltip("Child camera transform. Pitches up/down, the body rotates only around Y")]
    public Transform playerCamera;

    [Tooltip("Hands camera (Overlay, renders only the Weapon layer). Disabled on remote players")]
    public GameObject weaponCamera;

    [Header("Movement")]
    public float moveSpeed = 6f;
    public float sprintSpeed = 8f;
    [Tooltip("Sprint speed while moving sideways or backwards")]
    public float sideSprintSpeed = 7f;
    [Tooltip("How fast the speed changes between walking and sprinting")]
    public float sprintAcceleration = 5f;
    public KeyCode sprintKey = KeyCode.LeftShift;
    public float jumpForce = 6f;
    public float gravity   = -20f;

    [Header("Crouch")]
    public KeyCode crouchKey = KeyCode.LeftControl;
    public float crouchSpeed = 3f;
    public float crouchHeight = 1.15f;
    [Tooltip("How far the camera goes down")]
    public float crouchCameraDrop = 0.5f;
    [Tooltip("Seconds to sit down or stand up")]
    public float crouchTime = 0.18f;
    [Tooltip("Does not stand up under these")]
    public LayerMask ceilingMask = 1;

    [Header("Water")]
    [Tooltip("Speed in deep water, as part of the normal speed")]
    [Range(0.1f, 1f)] public float waterSpeed = 0.55f;
    public float deepWater = 0.8f;
    [Tooltip("Stands up in water deeper than this")]
    public float crouchWaterDepth = 0.45f;

    [Header("Swimming")]
    [Tooltip("Swims in water deeper than this. The body stays this deep under the surface")]
    public float swimDepth = 0.85f;
    public float swimSpeed = 3.4f;
    [Tooltip("The current brings swimmers back when they are this far from the middle of the island")]
    public float seaLimit = 940f;

    [Header("Look")]
    public float mouseSensitivity = 2f;
    public float minPitch = -80f;
    public float maxPitch = 80f;
    
    public Animator _animatorBody;
    public Animator _animatorHands;
    
    CharacterController _controller;
    PhotonView _photonView;
    NetworkHealth _health;
    WeaponHotbar _hotbar;
    PlayerStamina _stamina;
    BushWalker _bushes;

    float _pitch;
    float _verticalVelocity;
    float _speed;
    float _standHeight;
    float _cameraHeight;
    float _crouch;
    Vector3 lastPosition;

    public bool IsGrounded => _controller.isGrounded || IsSwimming;
    public bool IsSwimming { get; private set; }
    public bool IsSprinting { get; private set; }
    public bool IsCrouching { get; set; }
    public float CrouchAmount => _crouch;
    public Vector3 Push { get; set; }

    void Awake()
    {
        _controller = GetComponent<CharacterController>();
        _photonView = GetComponent<PhotonView>();
        _health = GetComponent<NetworkHealth>();
        _hotbar = GetComponent<WeaponHotbar>();
        _stamina = GetComponent<PlayerStamina>();
        _bushes = GetComponent<BushWalker>();
        _standHeight = _controller.height;
        if (playerCamera != null) _cameraHeight = playerCamera.localPosition.y;
    }

    void Start()
    {
        lastPosition = transform.position;
        bool isMine = _photonView.IsMine;

        if (playerCamera != null)
        {
            foreach (Camera cam in playerCamera.GetComponentsInChildren<Camera>(true))
                cam.enabled = isMine;

        }
        foreach (AudioListener listener in GetComponentsInChildren<AudioListener>(true))
            listener.enabled = isMine;
        if (!isMine) return;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible   = false;
    }

    void Update()
    {
        MoveAnimation();
        if (!_photonView.IsMine)
        {
            ApplyCrouch();
            return;
        }

        bool frozen = RecipeBookUI.IsOpen || PauseMenu.IsOpen || (_health != null && _health.IsDead);
        if (!frozen) Look();
        bool wantsCrouch = !frozen && Input.GetKey(crouchKey) && WaterBody.Depth(transform.position) < crouchWaterDepth;
        IsCrouching = wantsCrouch || IsCrouching && !CanStand();
        ApplyCrouch();
        Move(frozen);
    }

    void ApplyCrouch()
    {
        float target = IsCrouching && (_health == null || !_health.IsDead) ? 1f : 0f;
        if (Mathf.Approximately(_crouch, target)) return;

        _crouch = Mathf.MoveTowards(_crouch, target, Time.deltaTime / Mathf.Max(0.01f, crouchTime));
        float blend = Mathf.SmoothStep(0f, 1f, _crouch);
        _controller.height = Mathf.Lerp(_standHeight, crouchHeight, blend);
        _controller.center = new Vector3(_controller.center.x, _controller.height * 0.5f, _controller.center.z);

        if (!_photonView.IsMine || playerCamera == null || _health != null && _health.IsDead) return;
        Vector3 position = playerCamera.localPosition;
        position.y = _cameraHeight - crouchCameraDrop * blend;
        playerCamera.localPosition = position;
    }

    bool CanStand()
    {
        float radius = _controller.radius * 0.9f;
        Vector3 from = transform.position + Vector3.up * (crouchHeight - radius);
        return !Physics.SphereCast(from, radius, Vector3.up, out _, _standHeight - crouchHeight, ceilingMask, QueryTriggerInteraction.Ignore);
    }

    void Look()
    {
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity * GameSettings.Sensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity * GameSettings.Sensitivity;

        transform.Rotate(Vector3.up * mouseX);

        _pitch = Mathf.Clamp(_pitch - mouseY, minPitch, maxPitch);
        if (playerCamera != null)
            playerCamera.localEulerAngles = new Vector3(_pitch, 0f, 0f);
    }

    void Move(bool frozen)
    {
        
        float x = frozen ? 0f : Input.GetAxisRaw("Horizontal");
        float z = frozen ? 0f : Input.GetAxisRaw("Vertical");

        bool moving = x != 0f || z != 0f;
        bool wantsSprint = moving && !IsCrouching && !IsSwimming && Input.GetKey(sprintKey);
        IsSprinting = _stamina != null ? _stamina.Tick(wantsSprint) : wantsSprint;
        float topSpeed = !IsSprinting ? moveSpeed : z > 0f ? sprintSpeed : sideSprintSpeed;
        _speed = moving ? Mathf.MoveTowards(Mathf.Max(_speed, moveSpeed), topSpeed, sprintAcceleration * Time.deltaTime) : moveSpeed;

        float pace = IsCrouching ? Mathf.Min(_speed, crouchSpeed) : _speed;
        pace *= Mathf.Lerp(1f, waterSpeed, WaterBody.Depth(transform.position) / deepWater);
        if (_bushes != null) pace *= _bushes.SpeedFactor;
        Vector3 move = (transform.right * x + transform.forward * z).normalized * pace + Push;

        float surface = 0f;
        IsSwimming = WaterBody.TryGetSurface(transform.position, out surface) && surface - transform.position.y > swimDepth - 0.08f;
        if (IsSwimming)
        {
            Vector3 stroke = (transform.right * x + transform.forward * z).normalized * swimSpeed;
            Vector3 outside = new Vector3(transform.position.x, 0f, transform.position.z);
            if (outside.magnitude > seaLimit) stroke -= outside.normalized * swimSpeed * 1.6f;
            float level = surface - swimDepth + Mathf.Sin(Time.time * 1.8f) * 0.05f;
            _verticalVelocity = Mathf.MoveTowards(Mathf.Max(_verticalVelocity, -7f), Mathf.Clamp((level - transform.position.y) * 4f, -3f, 3f), 30f * Time.deltaTime);
            move = stroke;
        }
        else if (_controller.isGrounded)
        {
            _verticalVelocity = -1f;

            if (!frozen && !IsCrouching && Input.GetButtonDown("Jump"))
                _verticalVelocity = jumpForce;
        }
        else
        {
            _verticalVelocity += gravity * Time.deltaTime;
        }

        move.y = _verticalVelocity;
        _controller.Move(move * Time.deltaTime);
    }

    void MoveAnimation()
    {
        Vector3 delta = transform.position - lastPosition;
        delta.y = 0f;
        lastPosition = transform.position;

        if (!_photonView.IsMine) return;

        Animator hands = _hotbar != null && _hotbar.EquippedAnimator != null ? _hotbar.EquippedAnimator : _animatorHands;
        if (hands == null || !hands.isActiveAndEnabled) return;
        hands.SetBool("IsRunning", delta.sqrMagnitude > 0.000001f);
    }
}
