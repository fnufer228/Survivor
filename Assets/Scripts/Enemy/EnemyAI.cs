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
    [Tooltip("Speed while walking to the golden boulder, as part of moveSpeed")]
    [SerializeField, Range(0.1f, 1f)] float marchSpeedFactor = 0.6f;
    [SerializeField] float turnSpeed = 360f;
    [SerializeField] float repathInterval = 0.25f;

    [Header("Golden boulder")]
    [Tooltip("Enemies spread around the boulder within this angle from the side they came from")]
    [SerializeField] float slotSpread = 50f;
    [SerializeField] float slotShiftWhenBlocked = 25f;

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

    NavMeshAgent _agent;
    NetworkHealth _health;
    Collider[] _colliders;
    NetworkHealth _target;
    NetworkHealth _pendingHit;
    Vector3 _lastPosition;
    Vector3 _destination;
    Vector3 _slotDirection;
    Vector3 _slot;
    bool _hasSlot;
    bool _hasDestination;
    Vector3? _faceTarget;
    float _nextAttack;
    float _busyUntil;
    float _nextRepath;
    float _stuckTime;

    void Awake()
    {
        _agent = GetComponent<NavMeshAgent>();
        _health = GetComponent<NetworkHealth>();
        _colliders = GetComponents<Collider>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null) animator.applyRootMotion = false;

        _agent.enabled = false;
        _agent.updateRotation = false;
        _agent.autoBraking = true;
        _agent.avoidancePriority = Random.Range(30, 70);
        _lastPosition = transform.position;
    }

    public void OnPhotonInstantiate(PhotonMessageInfo info)
    {
        object[] data = info.photonView.InstantiationData;
        if (data == null || data.Length < 3) return;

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
        if (_agent.enabled != controlled)
        {
            _agent.enabled = controlled;
            _hasDestination = false;
        }
        if (!controlled) return;

        if (!_agent.isOnNavMesh)
        {
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 10f, NavMesh.AllAreas))
                _agent.Warp(hit.position);
            return;
        }

        _faceTarget = null;
        UpdateTarget();

        GoldenBoulder boulder = GoldenBoulder.Instance;
        if (_target != null) ChasePlayer();
        else if (boulder != null && boulder.IsAlive) AttackBoulder(boulder);
        else Halt();

        Rotate();
    }

    void ChasePlayer()
    {
        _agent.speed = moveSpeed;
        Vector3 targetPos = _target.transform.position;

        if (Time.time < _busyUntil || Distance(targetPos) <= attackRange)
        {
            Halt();
            _faceTarget = targetPos;
            if (Time.time >= _busyUntil && Time.time >= _nextAttack) StartAttack(_target);
            return;
        }

        MoveTo(targetPos, repathInterval);
    }

    void AttackBoulder(GoldenBoulder boulder)
    {
        _agent.speed = moveSpeed * marchSpeedFactor;
        float reach = boulder.SurfaceDistance(transform.position);

        if (Time.time < _busyUntil || reach <= attackRange)
        {
            Halt();
            _faceTarget = boulder.Position;
            if (Time.time >= _busyUntil && Time.time >= _nextAttack) StartAttack(boulder.Health);
            return;
        }

        if (_hasDestination && !_agent.pathPending && _agent.velocity.sqrMagnitude < 0.04f) _stuckTime += Time.deltaTime;
        else _stuckTime = 0f;

        if (!_hasSlot)
        {
            PickSlot(boulder, 0f);
        }
        else if (ReachedDestination() || _stuckTime > 1.5f)
        {
            _stuckTime = 0f;
            PickSlot(boulder, Random.value < 0.5f ? slotShiftWhenBlocked : -slotShiftWhenBlocked);
        }

        if (_hasSlot) MoveTo(_slot, 1f);
    }

    void PickSlot(GoldenBoulder boulder, float shift)
    {
        if (!_hasSlot || shift == 0f)
        {
            Vector3 away = transform.position - boulder.Position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = Random.insideUnitSphere;
            away.y = 0f;
            _slotDirection = Quaternion.Euler(0f, Random.Range(-slotSpread, slotSpread) * 0.5f, 0f) * away.normalized;
        }
        else
        {
            _slotDirection = Quaternion.Euler(0f, shift, 0f) * _slotDirection;
        }

        Vector3 point = boulder.Position + _slotDirection * (boulder.Radius + attackRange * 0.6f);
        if (NavMesh.SamplePosition(point, out NavMeshHit hit, 3f, NavMesh.AllAreas))
        {
            _slot = hit.position;
            _hasSlot = true;
            _hasDestination = false;
        }
    }

    bool ReachedDestination()
    {
        return _hasDestination && !_agent.pathPending && _agent.remainingDistance <= _agent.stoppingDistance + 0.2f;
    }

    void MoveTo(Vector3 destination, float interval)
    {
        if (_agent.isStopped) _agent.isStopped = false;

        bool changed = !_hasDestination || (destination - _destination).sqrMagnitude > 0.25f;
        if (!changed || Time.time < _nextRepath && _hasDestination) return;

        _nextRepath = Time.time + interval;
        if (_agent.SetDestination(destination))
        {
            _destination = destination;
            _hasDestination = true;
        }
    }

    void Halt()
    {
        if (!_agent.isStopped)
        {
            _agent.isStopped = true;
            _agent.velocity = Vector3.zero;
        }
        _hasDestination = false;
    }

    void Rotate()
    {
        Vector3 look;
        if (_faceTarget.HasValue)
        {
            look = _faceTarget.Value - transform.position;
        }
        else
        {
            look = _agent.velocity;
            if (look.sqrMagnitude < 0.25f) return;
        }

        look.y = 0f;
        if (look.sqrMagnitude < 0.0001f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), turnSpeed * Time.deltaTime);
    }

    void UpdateTarget()
    {
        GoldenBoulder boulder = GoldenBoulder.Instance;
        bool huntAnywhere = boulder == null || !boulder.IsAlive;

        if (_target != null && (_target.IsDead || !huntAnywhere && Distance(_target.transform.position) > loseRange))
            _target = null;

        NetworkHealth closest = _target;
        float best = _target != null ? Distance(_target.transform.position) : huntAnywhere ? float.MaxValue : detectRange;

        foreach (NetworkHealth player in PlayerDeath.Players)
        {
            if (player == null || player.IsDead) continue;

            float distance = Distance(player.transform.position);
            if (distance < best)
            {
                best = distance;
                closest = player;
            }
        }

        if (closest != _target)
        {
            _target = closest;
            _hasDestination = false;
            if (_target == null) _hasSlot = false;
        }
    }

    float Distance(Vector3 point)
    {
        Vector3 delta = point - transform.position;
        delta.y = 0f;
        return delta.magnitude;
    }

    float Reach(NetworkHealth target)
    {
        GoldenBoulder boulder = GoldenBoulder.Instance;
        if (boulder != null && target == boulder.Health) return boulder.SurfaceDistance(transform.position);
        return Distance(target.transform.position);
    }

    void StartAttack(NetworkHealth target)
    {
        _nextAttack = Time.time + attackCooldown;
        _busyUntil = Time.time + attackDuration;
        _pendingHit = target;
        photonView.RPC(nameof(RPC_Attack), RpcTarget.All);
        StartCoroutine(HitFallback(target));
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
        if (Reach(target) > attackRange + 0.75f) return;

        target.TakeEnemyHit(attackDamage, photonView);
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
