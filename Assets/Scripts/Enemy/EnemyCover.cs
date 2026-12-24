using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(EnemyAI))]
public class EnemyCover : MonoBehaviour
{
    static readonly Collider[] Found = new Collider[48];

    [Header("Trees")]
    [SerializeField] LayerMask treeMask = 1 << 6;
    [Tooltip("Lower things do not hide anybody")]
    [SerializeField] float minHeight = 2.5f;
    [SerializeField] float searchRadius = 13f;
    [Tooltip("Never hides closer to the player than this")]
    [SerializeField] float playerDistance = 7.5f;
    [SerializeField] float gap = 0.55f;
    [Tooltip("How far it steps out from behind the tree to shoot")]
    [SerializeField] float sideStep = 0.95f;

    [Header("Behind other enemies")]
    [SerializeField] float allyRadius = 11f;
    [SerializeField] float behindAlly = 2.2f;
    [Tooltip("How often it goes behind an ally even if there is a tree")]
    [SerializeField, Range(0f, 1f)] float allyChance = 0.5f;

    [Header("Timing")]
    [SerializeField] Vector2 hideTime = new Vector2(0.9f, 2.1f);
    [Tooltip("Goes back to hide if there was no shot for this time")]
    [SerializeField] float peekTime = 2.6f;
    [SerializeField] float recheckInterval = 0.4f;
    [Tooltip("Changes the hiding place after this many shots")]
    [SerializeField] int shotsPerPlace = 3;

    EnemyAI _ai;
    EnemyRanged _ranged;
    Collider _tree;
    EnemyAI _ally;
    Vector3 _hide;
    Vector3 _peek;
    float _side = 1f;
    float _nextCheck;
    float _until;
    int _shots;
    bool _peeking;
    bool _arrived;
    Collider _last;

    public bool IsHidden => _arrived && !_peeking && (_tree != null || _ally != null);
    public bool BehindTree => _tree != null;
    public bool BehindAlly => _ally != null;

    void Awake()
    {
        _ai = GetComponent<EnemyAI>();
        _ranged = GetComponent<EnemyRanged>();
    }

    public void Forget()
    {
        _last = _tree;
        _tree = null;
        _ally = null;
        _peeking = false;
        _arrived = false;
        _shots = 0;
        _nextCheck = 0f;
    }

    public void Shoot()
    {
        _shots++;
        _peeking = false;
        _arrived = false;
        if (_shots >= shotsPerPlace) Forget();
    }

    public bool Plan(NetworkHealth target, out Vector3 spot, out bool peeking)
    {
        Vector3 player = target.transform.position;
        if (Time.time >= _nextCheck)
        {
            _nextCheck = Time.time + recheckInterval;
            if (!Refresh(player)) Search(target, player);
        }

        spot = _peeking ? _peek : _hide;
        peeking = _peeking;
        if (_tree == null && _ally == null) return false;

        if (!_arrived)
        {
            if (Flat(transform.position - spot).magnitude > 0.35f) return true;
            _arrived = true;
            _until = Time.time + (_peeking ? peekTime : Random.Range(hideTime.x, hideTime.y));
            return true;
        }

        if (Time.time < _until) return true;
        if (_peeking) _side = -_side;
        _peeking = !_peeking;
        _arrived = false;
        Refresh(player);
        spot = _peeking ? _peek : _hide;
        peeking = _peeking;
        return true;
    }

    bool Refresh(Vector3 player)
    {
        if (_tree != null && _tree.gameObject.activeInHierarchy && Place(_tree, player, _side)) return true;
        if (_ally != null && IsShield(_ally, player) && PlaceBehind(_ally, player)) return true;
        _tree = null;
        _ally = null;
        return false;
    }

    void Search(NetworkHealth target, Vector3 player)
    {
        _peeking = false;
        _arrived = false;
        _shots = 0;
        if (Random.value < allyChance && FindAlly(player) || FindTree(target, player)) return;
        FindAlly(player);
    }

    bool FindAlly(Vector3 player)
    {
        EnemyAI ally = null;
        float best = allyRadius;
        foreach (EnemyAI enemy in EnemyAI.Active)
        {
            if (!IsShield(enemy, player)) continue;
            float distance = Flat(enemy.transform.position - transform.position).magnitude;
            if (distance >= best) continue;
            best = distance;
            ally = enemy;
        }
        if (ally == null || !PlaceBehind(ally, player)) return false;
        _ally = ally;
        return true;
    }

    bool FindTree(NetworkHealth target, Vector3 player)
    {
        Collider tree = null;
        float bestScore = float.MaxValue;
        int count = Physics.OverlapSphereNonAlloc(transform.position, searchRadius, Found, treeMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider candidate = Found[i];
            if (candidate.bounds.size.y < minHeight) continue;
            float score = Flat(candidate.bounds.center - transform.position).magnitude + (candidate == _last ? 6f : 0f);
            if (score >= bestScore) continue;

            float side = Random.value < 0.5f ? 1f : -1f;
            if (!Place(candidate, player, side) || !_ranged.HasSightFrom(_peek, target))
            {
                side = -side;
                if (!Place(candidate, player, side) || !_ranged.HasSightFrom(_peek, target)) continue;
            }
            bestScore = score;
            tree = candidate;
            _side = side;
        }

        _tree = tree;
        return tree != null && Place(tree, player, _side);
    }

    bool Place(Collider tree, Vector3 player, float side)
    {
        Bounds bounds = tree.bounds;
        Vector3 center = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        Vector3 away = Flat(center - player);
        float distance = away.magnitude;
        float radius = Mathf.Min(bounds.extents.x, bounds.extents.z);
        if (distance + radius < playerDistance) return false;

        away /= distance;
        float body = _ai.BodyRadius;
        Vector3 hide = center + away * (radius + body + gap);
        Vector3 peek = hide + Vector3.Cross(Vector3.up, away) * (side * (radius + sideStep));
        if (!Sample(hide, out _hide) || !Sample(peek, out _peek)) return false;
        return Flat(_peek - _hide).magnitude > radius * 0.8f;
    }

    bool PlaceBehind(EnemyAI ally, Vector3 player)
    {
        Vector3 away = Flat(ally.transform.position - player);
        float distance = away.magnitude;
        if (distance < 0.1f) return false;
        away /= distance;
        if (!Sample(ally.transform.position + away * Mathf.Max(behindAlly, playerDistance - distance), out _hide)) return false;
        _peek = _hide;
        return true;
    }

    bool IsShield(EnemyAI enemy, Vector3 player)
    {
        if (enemy == null || enemy == _ai || enemy.IsRanged || enemy.Health.IsDead || !enemy.HasTarget) return false;
        float allyDistance = Flat(enemy.transform.position - player).magnitude;
        return allyDistance < Flat(transform.position - player).magnitude + 3f
            && Flat(enemy.transform.position - transform.position).magnitude <= allyRadius * 1.3f;
    }

    static bool Sample(Vector3 point, out Vector3 place)
    {
        bool found = NavMesh.SamplePosition(point, out NavMeshHit hit, 0.9f, NavMesh.AllAreas);
        place = found ? hit.position : point;
        return found;
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}