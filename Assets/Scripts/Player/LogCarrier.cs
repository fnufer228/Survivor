using Photon.Pun;
using UnityEngine;

public class LogCarrier : MonoBehaviourPun, IHandCarrier, IPunObservable
{
    [SerializeField] private Camera playerCamera;
    [SerializeField] private PickupItemType logItem;
    [SerializeField] private BuildResource logResource;
    [SerializeField] private WeaponHotbar hotbar;
    [Tooltip("Logs on the body's shoulder, one per carried log")]
    [SerializeField] private GameObject[] bodyLogVisuals;
    [Tooltip("Logs the owner sees next to the hands, one per carried log")]
    [SerializeField] private GameObject[] handLogVisuals;
    [SerializeField] [Range(1, 4)] private int maxLogs = 2;
    [SerializeField] private float reach = 3f;
    [SerializeField] private LayerMask pickupMask = ~0;
    [SerializeField] private KeyCode pickupKey = KeyCode.E;
    [SerializeField] private KeyCode dropKey = KeyCode.G;

    [Header("Throwing")]
    [SerializeField] private float throwSpeed = 3.2f;
    [SerializeField] private float throwUp = 1.7f;
    [Tooltip("Part of the player's own speed added to the thrown log")]
    [SerializeField] [Range(0f, 1f)] private float carriedSpeed = 0.8f;
    [SerializeField] private float throwSpin = 2.2f;
    [Tooltip("The log does not start inside of these")]
    [SerializeField] private LayerMask obstacleMask = 1;

    [Header("First person sway")]
    [SerializeField] private Transform handRig;
    [SerializeField] private float swayHeight = 0.014f;
    [SerializeField] private float swaySide = 0.009f;
    [SerializeField] private float stepsPerMeter = 0.42f;

    private int carried;
    private int pending;
    private float pendingUntil;
    private DroppedItem aimed;
    private CharacterController controller;
    private float stepPhase;
    private float swayWeight;

    public int Carried => carried;
    public bool IsFull => carried + pending >= maxLogs;

    private void OnEnable()
    {
        DropManager.LocalPicked += OnPicked;
    }

    private void OnDisable()
    {
        DropManager.LocalPicked -= OnPicked;
        SetAimed(null);
    }

    private void Start()
    {
        if (hotbar == null) hotbar = GetComponent<WeaponHotbar>();
        controller = GetComponent<CharacterController>();
        Refresh();
    }

    private void Update()
    {
        if (!photonView.IsMine) return;

        if (pending > 0 && Time.time > pendingUntil) pending = 0;

        UpdateAim();

        if (!PauseMenu.IsOpen && Input.GetKeyDown(pickupKey) && aimed != null && !IsFull && DropManager.Instance != null)
        {
            pending++;
            pendingUntil = Time.time + 2f;
            DropManager.Instance.Pickup(aimed);
            SetAimed(null);
        }

        if (!PauseMenu.IsOpen && Input.GetKeyDown(dropKey) && carried > 0)
            DropOne();

        Sway();
    }

    private void Sway()
    {
        if (handRig == null) return;

        Vector3 velocity = controller != null ? controller.velocity : Vector3.zero;
        velocity.y = 0f;
        float speed = velocity.magnitude;
        swayWeight = Mathf.MoveTowards(swayWeight, carried > 0 && speed > 0.5f ? 1f : 0f, 4f * Time.deltaTime);
        if (swayWeight <= 0f && handRig.localPosition == Vector3.zero) return;

        stepPhase += speed * stepsPerMeter * Mathf.PI * 2f * Time.deltaTime * 0.5f;
        handRig.localPosition = new Vector3(Mathf.Sin(stepPhase) * swaySide, -Mathf.Abs(Mathf.Cos(stepPhase)) * swayHeight, 0f) * swayWeight;
    }

    private void UpdateAim()
    {
        DroppedItem target = null;
        if (playerCamera != null && !IsFull)
        {
            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, reach, pickupMask, QueryTriggerInteraction.Ignore))
            {
                DroppedItem item = hit.collider.GetComponentInParent<DroppedItem>();
                if (item != null && item.Type == logItem) target = item;
            }
        }
        SetAimed(target);
    }

    private void SetAimed(DroppedItem target)
    {
        if (target == aimed) return;
        if (aimed != null) InteractOutline.Hide(aimed);
        aimed = target;
        if (aimed != null) InteractOutline.Show(aimed);
    }

    private void OnPicked(PickupItemType type, int amount)
    {
        if (!photonView.IsMine || logItem == null || type != logItem) return;
        pending = Mathf.Max(0, pending - amount);
        SetCarried(carried + amount);
    }

    private void DropOne()
    {
        if (DropManager.Instance == null || logItem == null) return;

        Transform view = playerCamera.transform;
        Vector3 forward = Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.01f) forward = transform.forward;
        Vector3 side = Vector3.Cross(Vector3.up, forward);

        Vector3 offset = forward * 0.9f + side * 0.35f + Vector3.down * 0.35f;
        float free = offset.magnitude;
        if (Physics.SphereCast(view.position, 0.3f, offset / free, out RaycastHit hit, free, obstacleMask, QueryTriggerInteraction.Ignore))
            free = hit.distance;
        Vector3 start = view.position + offset.normalized * free;

        Vector3 run = controller != null ? controller.velocity : Vector3.zero;
        run.y = 0f;
        Vector3 velocity = view.forward * throwSpeed + Vector3.up * throwUp + run * carriedSpeed;

        float turn = Random.value < 0.5f ? 1f : -1f;
        Quaternion rotation = Quaternion.LookRotation(forward) * Quaternion.Euler(0f, -90f + turn * Random.Range(25f, 45f), Random.Range(-10f, 10f));
        Vector3 spin = Vector3.up * (turn * throwSpin * Random.Range(0.6f, 1f)) + side * throwSpin;

        DropManager.Instance.RequestToss(logItem, start, rotation, velocity, spin);
        SetCarried(carried - 1);
    }

    private void SetCarried(int value)
    {
        int before = carried;
        carried = Mathf.Clamp(value, 0, maxLogs);
        if (before == carried) return;
        Refresh();
    }

    private void Refresh()
    {
        ShowLogs(bodyLogVisuals, carried);
        ShowLogs(handLogVisuals, photonView.IsMine ? carried : 0);

        if (hotbar != null) hotbar.SetHandsBusy(carried > 0);
    }

    private static void ShowLogs(GameObject[] visuals, int count)
    {
        if (visuals == null) return;
        for (int i = 0; i < visuals.Length; i++)
            if (visuals[i] != null) visuals[i].SetActive(i < count);
    }

    public bool IsCarrying(BuildResource resource)
    {
        return resource != null && resource == logResource && carried > 0;
    }

    public bool TryTake(BuildResource resource)
    {
        if (!IsCarrying(resource)) return false;
        SetCarried(carried - 1);
        return true;
    }

    public void Give(BuildResource resource)
    {
        if (resource == logResource) SetCarried(carried + 1);
    }

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            stream.SendNext((byte)carried);
            return;
        }

        int value = (byte)stream.ReceiveNext();
        if (value != carried)
        {
            carried = value;
            Refresh();
        }
    }
}
