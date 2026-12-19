using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(NetworkHealth))]
public class EnemyAI : MonoBehaviourPun, IPunInstantiateMagicCallback
{
    public static readonly List<EnemyAI> Active = new List<EnemyAI>();

    [Header("Detection")]
    [SerializeField] float detectRange = 15f;
    [SerializeField] float loseRange = 25f;

    [Header("Movement")]
    [SerializeField] float moveSpeed = 3.5f;
    [SerializeField, Range(0.1f, 1f)] float patrolSpeedFactor = 0.45f;
    [SerializeField] float turnSpeed = 540f;
    [SerializeField] float repathInterval = 0.25f;

    [Header("Patrol")]
    [Tooltip("Each patrol point is this fraction of the current distance to the golden boulder")]
    [SerializeField, Range(0.3f, 0.95f)] float approachFactor = 0.75f;
    [SerializeField] float patrolAngle = 45f;
    [SerializeField] float boulderRingRadius = 10f;
    [SerializeField] float homeWanderRadius = 10f;
    [SerializeField] Vector2 patrolWait = new Vector2(1f, 3f);

    [Header("Attack")]
    [SerializeField] int attackDamage = 10;
    [SerializeField] float attackRange = 2f;
    [SerializeField] float attackCooldown = 1.5f;
    [SerializeField] float attackHitDelay = 0.45f;
    [SerializeField] float attackDuration = 1f;

    [Header("Animation")]
    [SerializeField] Animator animator;

    static readonly int SpeedHash = Animator.StringToHash("Speed");
    static readonly int AttackHash = Animator.StringToHash("Attack");
    static readonly int HitHash = Animator.StringToHash("Hit");
    static readonly int DeadHash = Animator.StringToHash("Dead");

    public bool IsWaveEnemy { get; private set; }
    public bool DespawnScheduled { get; private set; }

    NavMeshAgent _agent;
    NetworkHealth _health;
    Collider[] _colliders;
    NetworkHealth _target;
    NetworkHealth _pendingHit;
    Vector3 _home;
    Vector3 _lastPosition;
    bool _hasPatrolPoint;
    float _waitUntil;
    float _nextAttack;
    float _busyUntil;
    float _nextRepath;

    void Awake()
    {
        _agent = GetComponent<NavMeshAgent>();
        _health = GetComponent<NetworkHealth>();
        _colliders = GetComponents<Collider>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null) animator.applyRootMotion = false;

        _agent.enabled = false;
        _agent.updateRotation = true;
        _home = transform.position;
        _lastPosition = transform.position;
    }

    public void OnPhotonInstantiate(PhotonMessageInfo info)
    {
        object[] data = info.photonView.InstantiationData;
        if (data == null || data.Length < 3) return;

        IsWaveEnemy = true;
        _health.ScaleMaxHealth((float)data[0]);
        attackDamage = Mathf.Max(1, Mathf.RoundToInt(attackDamage * (float)data[1]));
        moveSpeed *= (float)data[2];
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
        UpdateAnimation();

        bool controlled = PhotonNetwork.InRoom && photonView.IsMine && !_health.IsDead;
        if (_agent.enabled != controlled) _agent.enabled = controlled;
        if (!controlled) return;

        if (!_agent.isOnNavMesh)
        {
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 10f, NavMesh.AllAreas))
                _agent.Warp(hit.position);
            return;
        }

        UpdateTarget();

        if (_target != null) Chase();
        else Patrol();
    }

    void Chase()
    {
        _hasPatrolPoint = false;
        _agent.speed = moveSpeed;

        if (Time.time < _busyUntil)
        {
            Stop();
            FaceTarget();
            return;
        }

        float distance = Distance(_target);
        if (distance > attackRange)
        {
            _agent.isStopped = false;
            if (Time.time >= _nextRepath)
            {
                _nextRepath = Time.time + repathInterval;
                _agent.SetDestination(_target.transform.position);
            }
            return;
        }

        Stop();
        FaceTarget();
        if (Time.time >= _nextAttack) StartAttack();
    }

    void Patrol()
    {
        _agent.speed = moveSpeed * patrolSpeedFactor;

        if (_hasPatrolPoint)
        {
            if (!_agent.pathPending && _agent.remainingDistance <= _agent.stoppingDistance + 0.3f)
            {
                _hasPatrolPoint = false;
                _waitUntil = Time.time + Random.Range(patrolWait.x, patrolWait.y);
                Stop();
            }
            return;
        }

        if (Time.time < _waitUntil) return;
        PickPatrolPoint();
    }

    void PickPatrolPoint()
    {
        Vector3 candidate;
        GoldenBoulder boulder = GoldenBoulder.Instance;

        if (boulder != null)
        {
            Vector3 fromBoulder = transform.position - boulder.Position;
            fromBoulder.y = 0f;
            float distance = fromBoulder.magnitude;
            Vector3 direction = distance > 0.1f ? fromBoulder / distance : Random.insideUnitSphere;
            direction.y = 0f;
            direction = Quaternion.Euler(0f, Random.Range(-patrolAngle, patrolAngle), 0f) * direction.normalized;

            float nextDistance = Mathf.Max(boulderRingRadius, distance * approachFactor);
            candidate = boulder.Position + direction * nextDistance;
        }
        else
        {
            Vector2 offset = Random.insideUnitCircle * homeWanderRadius;
            candidate = _home + new Vector3(offset.x, 0f, offset.y);
        }

        if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 8f, NavMesh.AllAreas) && _agent.SetDestination(hit.position))
        {
            _agent.isStopped = false;
            _hasPatrolPoint = true;
        }
        else
        {
            _waitUntil = Time.time + 0.5f;
        }
    }

    void Stop()
    {
        if (!_agent.isStopped) _agent.isStopped = true;
    }

    void FaceTarget()
    {
        if (_target == null) return;
        Vector3 toTarget = _target.transform.position - transform.position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude < 0.0001f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(toTarget), turnSpeed * Time.deltaTime);
    }

    void UpdateTarget()
    {
        if (_target != null && (_target.IsDead || Distance(_target) > loseRange))
            _target = null;

        NetworkHealth closest = _target;
        float best = _target != null ? Distance(_target) : detectRange;

        foreach (NetworkHealth health in PlayerDeath.Players)
        {
            if (health == null || health.IsDead) continue;

            float distance = Distance(health);
            if (distance < best)
            {
                best = distance;
                closest = health;
            }
        }

        if (closest != _target) _nextRepath = 0f;
        _target = closest;
    }

    float Distance(NetworkHealth other)
    {
        Vector3 delta = other.transform.position - transform.position;
        delta.y = 0f;
        return delta.magnitude;
    }

    void StartAttack()
    {
        _nextAttack = Time.time + attackCooldown;
        _busyUntil = Time.time + attackDuration;
        _pendingHit = _target;
        photonView.RPC(nameof(RPC_Attack), RpcTarget.All);
        StartCoroutine(HitFallback(_target));
    }

    void Attack()
    {
        if (photonView.IsMine) ResolveHit();
    }

    IEnumerator HitFallback(NetworkHealth target)
    {
        yield return new WaitForSeconds(attackHitDelay);
        if (_pendingHit == target) ResolveHit();
    }

    void ResolveHit()
    {
        NetworkHealth target = _pendingHit;
        _pendingHit = null;
        if (_health.IsDead || target == null || target.IsDead) return;
        if (Distance(target) > attackRange + 0.75f) return;

        target.TakeEnemyHit(attackDamage, photonView);
    }

    public void ScheduleDespawn(float delay)
    {
        if (DespawnScheduled || !photonView.IsMine) return;
        DespawnScheduled = true;
        StartCoroutine(DespawnAfter(delay));
    }

    IEnumerator DespawnAfter(float delay)
    {
        yield return new WaitForSeconds(delay);
        _health.Kill();
    }

    [PunRPC]
    void RPC_Attack()
    {
        if (animator != null) animator.SetTrigger(AttackHash);
    }

    void OnDamaged()
    {
        if (_health.IsDead || animator == null) return;
        animator.SetTrigger(HitHash);
    }

    void OnDied()
    {
        StopAllCoroutines();
        _target = null;
        _pendingHit = null;
        if (_agent.enabled) _agent.enabled = false;
        foreach (Collider col in _colliders) col.enabled = false;
        if (animator != null) animator.SetBool(DeadHash, true);
        Active.Remove(this);
    }

    void UpdateAnimation()
    {
        Vector3 delta = transform.position - _lastPosition;
        delta.y = 0f;
        _lastPosition = transform.position;

        if (animator == null || Time.deltaTime <= 0f) return;
        float speed = _health.IsDead ? 0f : delta.magnitude / Time.deltaTime;
        animator.SetFloat(SpeedHash, speed, 0.1f, Time.deltaTime);
    }
}
