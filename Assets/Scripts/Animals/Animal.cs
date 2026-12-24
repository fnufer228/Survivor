using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(NetworkHealth))]
public class Animal : MonoBehaviourPun
{
    public static readonly List<Animal> Active = new List<Animal>();

    [Header("Identity")]
    [Tooltip("Animals of one kind panic together")]
    [SerializeField] string kind = "deer";

    [Header("Movement")]
    [SerializeField] float walkSpeed = 1.4f;
    [SerializeField] float runSpeed = 9f;
    [SerializeField] float turnSpeed = 420f;
    [SerializeField] float wanderRadius = 12f;
    [SerializeField] Vector2 restTime = new Vector2(3f, 9f);

    [Header("Fear")]
    [Tooltip("Lifts the head and watches a player inside this range")]
    [SerializeField] float alertRange = 20f;
    [Tooltip("Runs away from a player inside this range")]
    [SerializeField] float fleeRange = 12f;
    [Tooltip("Stops running once everyone is farther than this")]
    [SerializeField] float safeRange = 28f;
    [SerializeField] float fleeStep = 14f;
    [SerializeField] float panicTime = 6f;
    [SerializeField] float herdRange = 16f;
    [Tooltip("Never runs closer than this to the camp")]
    [SerializeField] float campRadius = 24f;

    static readonly float[] FleeAngles = { 0f, 30f, -30f, 65f, -65f, 100f, -100f, 140f, -140f };

    NavMeshAgent _agent;
    NetworkHealth _health;
    Collider[] _colliders;
    Vector3 _threatPoint;
    float _panicUntil;
    float _restUntil;
    float _nextDecision;
    float _stuckTime;
    bool _fleeing;
    bool _hasDestination;

    public NetworkHealth Health => _health;
    public Transform Watched { get; private set; }

    void Awake()
    {
        _agent = GetComponent<NavMeshAgent>();
        _health = GetComponent<NetworkHealth>();
        _colliders = GetComponentsInChildren<Collider>();
        _agent.enabled = false;
        _agent.updateRotation = false;
        _agent.avoidancePriority = Random.Range(60, 90);
        _restUntil = Time.time + Random.Range(0f, restTime.y);
    }

    void OnEnable()
    {
        Active.Add(this);
        _health.Damaged += OnDamaged;
        _health.Died += OnDied;
    }

    void OnDisable()
    {
        Active.Remove(this);
        _health.Damaged -= OnDamaged;
        _health.Died -= OnDied;
    }

    void Update()
    {
        if (_health.IsDead) return;

        Transform threat = ClosestThreat(out float distance);
        Watched = distance < alertRange ? threat : null;

        bool controlled = PhotonNetwork.InRoom && photonView.IsMine;
        if (_agent.enabled != controlled)
        {
            _agent.enabled = controlled;
            _hasDestination = false;
        }
        if (!controlled) return;

        if (!_agent.isOnNavMesh)
        {
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 12f, NavMesh.AllAreas)) _agent.Warp(hit.position);
            return;
        }

        if (threat != null && distance < fleeRange)
        {
            if (!_fleeing) _nextDecision = 0f;
            Scare(threat.position, 1.5f);
        }
        else if (_fleeing && threat != null && distance < safeRange)
        {
            _threatPoint = threat.position;
            _panicUntil = Mathf.Max(_panicUntil, Time.time + 0.5f);
        }

        if (Time.time < _panicUntil) Flee();
        else if (Watched != null) Stop();
        else Wander();

        Turn();
    }

    Transform ClosestThreat(out float distance)
    {
        Transform closest = null;
        distance = float.MaxValue;

        foreach (NetworkHealth player in PlayerDeath.Players)
        {
            if (player == null || player.IsDead) continue;
            float d = Distance(player.transform.position);
            if (d >= distance) continue;
            distance = d;
            closest = player.transform;
        }

        foreach (EnemyAI enemy in EnemyAI.Active)
        {
            if (enemy == null) continue;
            float d = Distance(enemy.transform.position) * 1.6f;
            if (d >= distance) continue;
            distance = d;
            closest = enemy.transform;
        }
        return closest;
    }

    public void Scare(Vector3 from, float seconds)
    {
        _threatPoint = from;
        _panicUntil = Mathf.Max(_panicUntil, Time.time + seconds);
    }

    void Flee()
    {
        if (!_fleeing)
        {
            _fleeing = true;
            _hasDestination = false;
        }
        _agent.speed = runSpeed;
        _agent.acceleration = runSpeed * 3.5f;

        if (_hasDestination && _agent.velocity.sqrMagnitude < 0.2f) _stuckTime += Time.deltaTime;
        else _stuckTime = 0f;

        bool arrived = !_hasDestination || !_agent.pathPending && _agent.remainingDistance < 2.5f;
        if (!arrived && _stuckTime < 0.5f && Time.time < _nextDecision) return;

        _nextDecision = Time.time + Random.Range(0.8f, 1.4f);
        _stuckTime = 0f;

        Vector3 away = transform.position - _threatPoint;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = transform.forward;
        away = Quaternion.Euler(0f, Random.Range(-22f, 22f), 0f) * away.normalized;

        Vector3 best = Vector3.zero;
        float bestScore = float.MinValue;
        foreach (float angle in FleeAngles)
        {
            Vector3 point = transform.position + Quaternion.Euler(0f, angle, 0f) * away * fleeStep;
            if (!NavMesh.SamplePosition(point, out NavMeshHit hit, 5f, NavMesh.AllAreas)) continue;

            float score = Flat(hit.position - _threatPoint) - Mathf.Abs(angle) * 0.04f;
            if (NearCamp(hit.position)) score -= 40f;
            if (NavMesh.Raycast(transform.position, hit.position, out _, NavMesh.AllAreas)) score -= 3f;
            if (score <= bestScore) continue;
            bestScore = score;
            best = hit.position;
        }
        if (bestScore > float.MinValue) Go(best);
    }

    void Wander()
    {
        if (_fleeing)
        {
            _fleeing = false;
            Rest();
        }

        _agent.speed = walkSpeed;
        _agent.acceleration = walkSpeed * 4f;

        if (_hasDestination)
        {
            if (!_agent.pathPending && _agent.remainingDistance < 0.5f || Time.time > _nextDecision) Rest();
            return;
        }
        if (Time.time < _restUntil) return;

        for (int i = 0; i < 5; i++)
        {
            Vector2 offset = Random.insideUnitCircle * wanderRadius;
            Vector3 point = transform.position + new Vector3(offset.x, 0f, offset.y);
            if (NearCamp(point) || !NavMesh.SamplePosition(point, out NavMeshHit hit, 3f, NavMesh.AllAreas)) continue;
            Go(hit.position);
            _nextDecision = Time.time + 15f;
            return;
        }
        Rest();
    }

    void Rest()
    {
        Stop();
        _restUntil = Time.time + Random.Range(restTime.x, restTime.y);
    }

    void Stop()
    {
        _hasDestination = false;
        if (_agent.hasPath) _agent.ResetPath();
    }

    void Go(Vector3 point)
    {
        _hasDestination = _agent.SetDestination(point);
    }

    void Turn()
    {
        Vector3 look = _agent.velocity;
        look.y = 0f;
        if (look.sqrMagnitude < 0.05f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), turnSpeed * Time.deltaTime);
    }

    bool NearCamp(Vector3 point)
    {
        GoldenBoulder boulder = GoldenBoulder.Instance;
        return boulder != null && Flat(point - boulder.Position) < campRadius;
    }

    float Distance(Vector3 point) => Flat(point - transform.position);

    static float Flat(Vector3 delta)
    {
        delta.y = 0f;
        return delta.magnitude;
    }

    void OnDamaged()
    {
        if (!photonView.IsMine || _health.IsDead) return;

        Transform threat = ClosestThreat(out _);
        Vector3 from = threat != null ? threat.position : transform.position - transform.forward;
        _nextDecision = 0f;
        Scare(from, panicTime);

        foreach (Animal other in Active)
            if (other != this && other.kind == kind && Distance(other.transform.position) < herdRange) other.Scare(from, panicTime * 0.7f);
    }

    void OnDied()
    {
        Watched = null;
        if (_agent.enabled) _agent.enabled = false;
        foreach (Collider part in _colliders) part.enabled = false;
        Active.Remove(this);

        if (!photonView.IsMine) return;
        foreach (Animal other in Active)
            if (other.kind == kind && Distance(other.transform.position) < herdRange) other.Scare(transform.position, panicTime);
    }
}