using Photon.Pun;
using UnityEngine;

public class LogWallPlacer : MonoBehaviourPun
{
    static readonly Collider[] Overlaps = new Collider[24];

    [SerializeField] Camera cam;
    [SerializeField] LogCarrier carrier;
    [SerializeField] BuildingRecipe recipe;
    [SerializeField] BuildResource log;
    [SerializeField] float reach = 4.5f;
    [SerializeField] LayerMask groundMask;
    [SerializeField] LayerMask buildingMask;
    [SerializeField] LayerMask blueprintMask;
    [Tooltip("Everything a standing log must not touch")]
    [SerializeField] LayerMask blockingMask;

    [Header("Standing log")]
    [Tooltip("Distance between the centers of neighbouring logs")]
    [SerializeField] float spacing = 0.72f;
    [SerializeField] float radius = 0.3f;
    [SerializeField] float height = 2f;
    [Tooltip("How deep the log goes into the ground")]
    [SerializeField] float sink = 0.3f;
    [SerializeField] float maxSlope = 40f;

    [Header("Snapping to other logs")]
    [SerializeField] float snapDistance = 0.95f;
    [SerializeField, Range(1f, 90f)] float angleStep = 15f;
    [Tooltip("How strongly the wall keeps going straight, meters per degree")]
    [SerializeField] float straightness = 0.008f;
    [Tooltip("Looking straight at a finished wall only continues it, turning no more than this")]
    [SerializeField, Range(0f, 180f)] float wallBend = 50f;
    [Tooltip("Logs stay level with the neighbour if the ground differs less than this")]
    [SerializeField] float levelDifference = 0.2f;

    [Header("Look")]
    [SerializeField] Color validColor = new Color(0.4f, 1f, 0.5f, 0.35f);
    [SerializeField] Color invalidColor = new Color(1f, 0.3f, 0.3f, 0.35f);

    BuildGhost ghost;
    Vector3 position;
    float yaw;

    public bool IsAiming => ghost != null && ghost.gameObject.activeSelf;
    public bool IsValid { get; private set; }
    public Vector3 AimPosition => position;

    void OnDisable()
    {
        if (ghost != null) Destroy(ghost.gameObject);
        ghost = null;
    }

    void Update()
    {
        if (!photonView.IsMine) return;

        bool allowed = carrier.IsCarrying(log) && !BuildPlacer.IsPlacing && !RecipeBookUI.IsOpen && !CursorController.IsVisible;
        bool aiming = allowed && FindPlace();
        ShowGhost(aiming);
        if (!aiming) return;

        IsValid = CanStand();
        ghost.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        ghost.SetColor(IsValid ? validColor : invalidColor);

        if (Input.GetMouseButtonDown(0)) TryPlace();
    }

    void ShowGhost(bool visible)
    {
        if (visible && ghost == null) ghost = BuildGhost.Create(recipe, null);
        if (ghost != null && ghost.gameObject.activeSelf != visible) ghost.gameObject.SetActive(visible);
    }

    public bool TryPlace()
    {
        if (!IsAiming || !IsValid || BuildingManager.Instance == null) return false;
        BuildPlacer.UseMouse();
        if (!carrier.TryTake(log)) return false;
        BuildingManager.Instance.RequestBuild(recipe, position, yaw);
        return true;
    }

    bool FindPlace()
    {
        Ray ray = new Ray(cam.transform.position, cam.transform.forward);
        if (Physics.Raycast(ray, reach, blueprintMask, QueryTriggerInteraction.Collide)) return false;
        if (!Physics.Raycast(ray, out RaycastHit hit, reach, groundMask | buildingMask, QueryTriggerInteraction.Ignore)) return false;

        bool onGround = (groundMask & (1 << hit.collider.gameObject.layer)) != 0;
        if (Snap(hit.point, onGround ? 180f : wallBend)) return true;
        if (!onGround) return false;

        yaw = 0f;
        position = hit.point + Vector3.down * sink;
        return true;
    }

    bool Snap(Vector3 aim, float maxBend)
    {
        float bestScore = float.MaxValue;
        BuildingHealth anchor = null;
        Vector3 best = Vector3.zero;

        foreach (BuildingHealth wall in BuildingHealth.Active)
        {
            if (wall.Recipe != recipe || Flat(wall.transform.position - aim).magnitude > snapDistance + spacing) continue;

            Vector3 center = wall.transform.position;
            BuildingHealth neighbour = Neighbour(wall);
            float start = neighbour != null ? Angle(center - neighbour.transform.position) : 0f;

            for (float turn = 0f; turn < 360f; turn += angleStep)
            {
                Vector3 spot = center + Quaternion.Euler(0f, start + turn, 0f) * Vector3.forward * spacing;
                float distance = Flat(spot - aim).magnitude;
                if (distance > snapDistance || IsTaken(spot, spacing * 0.6f)) continue;

                float bend = Bend(wall, spot);
                if (bend > maxBend) continue;

                float score = distance + bend * straightness;
                if (score >= bestScore) continue;
                bestScore = score;
                best = spot;
                anchor = wall;
            }
        }

        if (anchor == null) return false;

        float baseHeight = anchor.transform.position.y;
        float ground = baseHeight + sink;
        if (Physics.Raycast(new Vector3(best.x, ground + 3f, best.z), Vector3.down, out RaycastHit hit, 8f, groundMask, QueryTriggerInteraction.Ignore))
            ground = hit.point.y;

        best.y = Mathf.Abs(ground - sink - baseHeight) <= levelDifference ? baseHeight : ground - sink;
        position = best;
        yaw = Mathf.Repeat(anchor.transform.eulerAngles.y + 97f, 360f);
        return true;
    }

    float Bend(BuildingHealth wall, Vector3 spot)
    {
        Vector3 forward = Flat(spot - wall.transform.position);
        float bend = float.MaxValue;
        foreach (BuildingHealth other in BuildingHealth.Active)
            if (IsNeighbour(wall, other))
                bend = Mathf.Min(bend, Vector3.Angle(forward, Flat(wall.transform.position - other.transform.position)));
        return bend < float.MaxValue ? bend : 0f;
    }

    BuildingHealth Neighbour(BuildingHealth wall)
    {
        foreach (BuildingHealth other in BuildingHealth.Active)
            if (IsNeighbour(wall, other)) return other;
        return null;
    }

    bool IsNeighbour(BuildingHealth wall, BuildingHealth other)
    {
        return other != wall && other.Recipe == recipe && Flat(other.transform.position - wall.transform.position).magnitude < spacing * 1.2f;
    }

    bool IsTaken(Vector3 spot, float gap)
    {
        foreach (BuildingHealth wall in BuildingHealth.Active)
            if (wall.Recipe == recipe && Flat(wall.transform.position - spot).magnitude < gap) return true;
        return false;
    }

    bool CanStand()
    {
        if (!Physics.Raycast(position + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 8f, groundMask, QueryTriggerInteraction.Ignore)) return false;
        if (Vector3.Angle(hit.normal, Vector3.up) > maxSlope || IsTaken(position, spacing * 0.6f)) return false;

        Vector3 bottom = hit.point + Vector3.up * (radius + 0.25f);
        Vector3 top = hit.point + Vector3.up * (height - radius);
        int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, Overlaps, blockingMask, QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++)
        {
            Collider col = Overlaps[i];
            BuildingHealth building = col.GetComponentInParent<BuildingHealth>();
            if (building != null && building.Recipe == recipe) continue;
            if (col.isTrigger && col.GetComponentInParent<BuildSite>() == null) continue;
            if (col.GetComponentInParent<DroppedItem>() != null) continue;
            return false;
        }
        return true;
    }

    static float Angle(Vector3 direction) => Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
