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

    [Header("Identity")]
    [SerializeField] string displayName = "";
    [SerializeField] bool isBoss;
    [Tooltip("Plays the hit reaction when damaged")]
    [SerializeField] bool canStagger = true;

    [Header("Detection")]
    [SerializeField] float detectRange = 15f;
    [SerializeField] float loseRange = 25f;
    [Tooltip("Sees players only inside this angle in front")]
    [SerializeField, Range(30f, 360f)] float viewAngle = 200f;
    [Tooltip("Notices players this close even behind its back")]
    [SerializeField] float hearRange = 5f;
    [Tooltip("Crouching players are noticed from this part of the distance")]
    [SerializeField, Range(0.1f, 1f)] float crouchedSight = 0.55f;
    [Tooltip("Trees, ground and buildings that hide players")]
    [SerializeField] LayerMask sightBlockers = 1 | 1 << 6 | 1 << 7 | 1 << 10;
    [Tooltip("Seconds it keeps hunting a player it does not see any more")]
    [SerializeField] float memory = 9f;
    [Tooltip("Calls other enemies within this distance when it sees a player")]
    [SerializeField] float alertRadius = 11f;

    [Header("Movement")]
    [SerializeField] float moveSpeed = 3.5f;
    [Tooltip("Walking speed on the way to the golden boulder. Runs only after seeing a player")]
    [SerializeField] float marchSpeed = 1.9f;
    [Tooltip("Speed in deep water, as part of the normal speed")]
    [SerializeField, Range(0.1f, 1f)] float waterSpeed = 0.6f;
    [Tooltip("Comes from different sides, up to this angle. 0 runs straight at the player")]
    [SerializeField, Range(0f, 120f)] float flankAngle = 65f;
    [SerializeField] float turnSpeed = 360f;
    [SerializeField] float repathInterval = 0.25f;

    [Header("Dash")]
    [Tooltip("Speed multiplier while dashing at a player. 1 turns the dash off")]
    [SerializeField, Min(1f)] float dashFactor = 1f;
    [SerializeField] float dashDistance = 9f;
    [SerializeField] float dashDuration = 0.8f;
    [SerializeField] float dashCooldown = 4f;
    [Tooltip("How far the enemy swings left and right while running at a player")]
    [SerializeField, Min(0f)] float weaveWidth = 0f;
    [SerializeField] float weaveSpeed = 3f;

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
    [Tooltip("Melee hits also hurt every player within this radius of the target. 0 turns it off")]
    [SerializeField, Min(0f)] float splashRadius = 0f;

    [Header("Buildings in the way")]
    [SerializeField] LayerMask buildingMask = 1 << 10;
    [Tooltip("How far it looks for the wall that blocks the way")]
    [SerializeField] float siegeDistance = 4.5f;
    [Tooltip("Ranged enemies come this close to a wall to break it")]
    [SerializeField] float siegeShootRange = 7f;
    [Tooltip("Seconds of breaking one wall before it looks for another way")]
    [SerializeField] float siegeTime = 7f;

    [Header("Being hit")]
    [Tooltip("Speed of the push away from the attacker. 0 turns it off")]
    [SerializeField, Min(0f)] float knockback = 2.6f;
    [Tooltip("Seconds it stumbles after a hit and does not run")]
    [SerializeField, Min(0f)] float staggerTime = 0.45f;
    [Tooltip("Part of the speed while it stumbles")]
    [SerializeField, Range(0f, 1f)] float staggerSpeed = 0.12f;

    [Header("Animation")]
    [SerializeField] Animator animator;

    static readonly int SpeedHash = Animator.StringToHash("Speed");
    static readonly int AttackHash = Animator.StringToHash("Attack");
    static readonly int HitHash = Animator.StringToHash("Hit");
    static readonly int HitSideHash = Animator.StringToHash("HitSide");
    static readonly int AttackState = Animator.StringToHash("Attack");
    static readonly int DeadHash = Animator.StringToHash("Dead");

    NavMeshAgent _agent;
    NetworkHealth _health;
    Collider[] _colliders;
    NetworkHealth _target;
    NetworkHealth _pendingHit;
    BuildingHealth _siege;
    BuildingHealth _pendingBuilding;
    float _siegeUntil;
    float _progressSince;
    Vector3 _progressPoint;
    bool _tracking;
    Vector3 _lastPosition;
    Vector3 _freePosition;
    bool _hasFreePosition;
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
    EnemyRanged _ranged;
    float _dashUntil;
    float _nextDash;
    float _weaveSeed;
    float _retreatUntil;
    float _nextRetreat;
    float _rageUntil;
    float _rageSpeed = 1f;
    float _rageDamage = 1f;
    bool _sight;
    float _nextSightCheck;
    float _nextLook;
    float _seenUntil;
    float _flank;
    float _nextFlank;
    EnemyCover _cover;
    EnemySpearThrow _spear;
    EnemyFlinch _flinch;
    CombatVoice _voice;
    Vector3 _push;
    float _staggerUntil;
    int _lastSide = -1;

    public string DisplayName => displayName;
    public bool IsBoss => isBoss;
    public bool IsAttacking => Time.time < _busyUntil;
    public bool HasTarget => _target != null;
    public NetworkHealth Target => _target;
    public bool IsRanged => _ranged != null;
    public NetworkHealth Health => _health;
    public Animator Animator => animator;
    public float BodyRadius => _agent.radius * transform.localScale.x;
    public BuildingHealth Siege => _siege;
    float Speed => moveSpeed * (Time.time < _rageUntil ? _rageSpeed : 1f);
    int Damage => Mathf.Max(1, Mathf.RoundToInt(attackDamage * (Time.time < _rageUntil ? _rageDamage : 1f)));

    void Awake()
    {
        _agent = GetComponent<NavMeshAgent>();
        _health = GetComponent<NetworkHealth>();
        _colliders = GetComponents<Collider>();
        _ranged = GetComponent<EnemyRanged>();
        _cover = GetComponent<EnemyCover>();
        _spear = GetComponent<EnemySpearThrow>();
        _flinch = GetComponent<EnemyFlinch>();
        _voice = GetComponent<CombatVoice>();
        _weaveSeed = Random.Range(0f, 10f);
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
            _hasFreePosition = false;
        }
        if (!controlled) return;

        if (!_agent.isOnNavMesh)
        {
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 10f, NavMesh.AllAreas))
                _agent.Warp(hit.position);
            _hasFreePosition = false;
            return;
        }

        ApplyPush();
        StayBehindWalls();

        _faceTarget = null;
        UpdateTarget();

        GoldenBoulder boulder = GoldenBoulder.Instance;
        if (_target != null) ChasePlayer();
        else if (boulder != null && boulder.IsAlive) AttackBoulder(boulder);
        else Halt();

        float depth = WaterBody.Depth(transform.position);
        if (depth > 0f) _agent.speed *= Mathf.Lerp(1f, waterSpeed, depth / 0.8f);
        if (Time.time < _staggerUntil) _agent.speed *= staggerSpeed;
        Rotate();
    }

    void ApplyPush()
    {
        if (_push.sqrMagnitude < 0.0001f) return;
        _agent.Move(_push * Time.deltaTime);
        _push = Vector3.MoveTowards(_push, Vector3.zero, 14f * Time.deltaTime);
    }

    void StayBehindWalls()
    {
        Vector3 position = transform.position;
        if (_hasFreePosition)
        {
            Vector3 step = position - _freePosition;
            step.y = 0f;
            float length = step.magnitude;
            if (length > 0.0001f && length < 3f)
            {
                Vector3 from = _freePosition + Vector3.up * 0.5f;
                float reach = length + BodyRadius * 0.5f;
                if (Physics.Raycast(from, step / length, out RaycastHit hit, reach, buildingMask, QueryTriggerInteraction.Ignore)
                    && hit.collider.GetComponentInParent<BuildingHealth>() != null)
                {
                    Vector3 allowed = Vector3.ProjectOnPlane(step, hit.normal);
                    allowed.y = 0f;
                    if (allowed.sqrMagnitude > 0f && Physics.Raycast(from, allowed.normalized, allowed.magnitude + BodyRadius * 0.5f, buildingMask, QueryTriggerInteraction.Ignore))
                        allowed = Vector3.zero;
                    Vector3 back = _freePosition + allowed;
                    back.y = position.y;
                    transform.position = back;
                    _agent.nextPosition = back;
                    _freePosition = back;
                    return;
                }
            }
        }

        _freePosition = position;
        _hasFreePosition = true;
    }

    void ChasePlayer()
    {
        _agent.speed = Speed;
        Vector3 targetPos = _target.transform.position;
        float distance = Distance(targetPos);
        bool busy = Time.time < _busyUntil;

        if (!busy && Retreat(targetPos, distance)) return;
        if (!busy && UseCover(targetPos, distance)) return;
        if (!busy && ThrowSpear(targetPos, distance)) return;

        if (_pendingBuilding == null && (busy && _siege == null || distance <= attackRange && CanSee(_target) && !WallBetween(targetPos)))
        {
            _siege = null;
            Halt();
            _faceTarget = targetPos;
            if (!busy && Time.time >= _nextAttack) StartAttack(_target);
            return;
        }

        if (BreakThrough(targetPos)) return;

        if (dashFactor > 1f)
        {
            if (Time.time >= _nextDash && distance <= dashDistance)
            {
                _dashUntil = Time.time + dashDuration;
                _nextDash = Time.time + dashCooldown;
            }
            if (Time.time < _dashUntil) _agent.speed *= dashFactor;
        }

        Vector3 way = weaveWidth > 0f ? Weave(targetPos, distance) : Flank(targetPos, distance);
        MoveTo(way, repathInterval);
    }

    bool UseCover(Vector3 targetPos, float distance)
    {
        if (_cover == null || _siege != null || _pendingBuilding != null || distance > attackRange) return false;
        if (!_cover.Plan(_target, out Vector3 spot, out bool peeking)) return false;

        if (Distance(spot) > 0.25f)
        {
            if (IsStuck())
            {
                _cover.Forget();
                return false;
            }
            MoveTo(spot, repathInterval);
            return true;
        }

        Halt();
        _faceTarget = targetPos;
        if (!peeking || Time.time < _nextAttack || !_ranged.HasSight(_target)) return true;
        _cover.Shoot();
        StartAttack(_target);
        return true;
    }

    bool ThrowSpear(Vector3 targetPos, float distance)
    {
        if (_spear == null || _siege != null || _pendingBuilding != null) return false;
        if (!_spear.TryThrow(_target, distance, Damage)) return false;
        Halt();
        _faceTarget = targetPos;
        return true;
    }

    Vector3 Flank(Vector3 targetPos, float distance)
    {
        if (flankAngle <= 0f || _ranged != null || distance < attackRange + 1.5f || distance > 16f) return targetPos;
        if (Time.time >= _nextFlank)
        {
            _nextFlank = Time.time + Random.Range(3f, 6f);
            _flank = Random.Range(-flankAngle, flankAngle);
        }

        Vector3 away = transform.position - targetPos;
        away.y = 0f;
        Vector3 point = targetPos + Quaternion.Euler(0f, _flank, 0f) * away.normalized * Mathf.Min(5f, distance * 0.5f);
        return NavMesh.SamplePosition(point, out NavMeshHit hit, 2f, NavMesh.AllAreas) ? hit.position : targetPos;
    }

    Vector3 Weave(Vector3 targetPos, float distance)
    {
        if (weaveWidth <= 0f || distance < 4f || Time.time < _dashUntil) return targetPos;

        Vector3 forward = (targetPos - transform.position).normalized;
        Vector3 side = Vector3.Cross(Vector3.up, forward);
        Vector3 point = transform.position + forward * Mathf.Min(5f, distance * 0.6f)
            + side * (Mathf.Sin(Time.time * weaveSpeed + _weaveSeed) * weaveWidth);
        return NavMesh.SamplePosition(point, out NavMeshHit hit, 2f, NavMesh.AllAreas) ? hit.position : targetPos;
    }

    bool Retreat(Vector3 targetPos, float distance)
    {
        if (_ranged == null || _ranged.RetreatRange <= 0f) return false;
        if (Time.time < _retreatUntil) return !ReachedDestination() || distance < _ranged.RetreatRange;
        if (distance > _ranged.RetreatRange || Time.time < _nextRetreat || !CanSee(_target)) return false;

        Vector3 away = transform.position - targetPos;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = -transform.forward;
        Vector3 point = transform.position + away.normalized * _ranged.RetreatStep;
        if (!NavMesh.SamplePosition(point, out NavMeshHit hit, 3f, NavMesh.AllAreas)) return false;

        _retreatUntil = Time.time + _ranged.RetreatTime;
        _nextRetreat = _retreatUntil + _ranged.RetreatCooldown;
        _hasDestination = false;
        MoveTo(hit.position, 0f);
        return true;
    }

    bool CanSee(NetworkHealth target)
    {
        if (_ranged == null) return true;
        if (Time.time >= _nextSightCheck)
        {
            _nextSightCheck = Time.time + 0.2f;
            _sight = _ranged.HasSight(target);
        }
        return _sight;
    }

    public void Enrage(float duration, float speedFactor, float damageFactor)
    {
        _rageUntil = Time.time + duration;
        _rageSpeed = speedFactor;
        _rageDamage = damageFactor;
    }

    public void Hold(float duration)
    {
        _busyUntil = Mathf.Max(_busyUntil, Time.time + duration);
        _nextAttack = Mathf.Max(_nextAttack, _busyUntil);
    }

    public void DelayAttack(float duration) => _nextAttack = Mathf.Max(_nextAttack, Time.time + duration);

    void AttackBoulder(GoldenBoulder boulder)
    {
        _agent.speed = Mathf.Min(Speed, marchSpeed);
        float reach = boulder.SurfaceDistance(transform.position);

        if (_pendingBuilding == null && (Time.time < _busyUntil && _siege == null || reach <= attackRange && CanSee(boulder.Health) && !WallBetween(boulder.Position)))
        {
            _siege = null;
            Halt();
            _faceTarget = boulder.Position;
            if (Time.time >= _busyUntil && Time.time >= _nextAttack) StartAttack(boulder.Health);
            return;
        }

        if (BreakThrough(boulder.Position)) return;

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

    bool BreakThrough(Vector3 goal)
    {
        bool busy = Time.time < _busyUntil;
        if (_siege != null && (!_siege.IsAlive || !busy && Time.time >= _siegeUntil))
        {
            _siege = null;
            _hasDestination = false;
        }

        if (_siege == null)
        {
            if (busy)
            {
                Halt();
                return true;
            }
            if (!IsStuck()) return false;
            _siege = BuildingHealth.Blocking(transform.position, goal, siegeDistance);
            if (_siege == null) return false;
            _siegeUntil = Time.time + siegeTime;
        }

        Vector3 point = _siege.ClosestPoint(transform.position + Vector3.up * 0.5f);
        float range = _ranged != null ? Mathf.Min(attackRange, siegeShootRange) : attackRange;
        if (busy || Distance(point) <= range)
        {
            Halt();
            _faceTarget = point;
            if (!busy && Time.time >= _nextAttack) StartSiegeAttack();
            return true;
        }

        MoveTo(point, 0.5f);
        return true;
    }

    bool IsStuck()
    {
        if (!_hasDestination)
        {
            _tracking = false;
            return false;
        }

        if (!_tracking)
        {
            _tracking = true;
            _progressSince = Time.time;
            _progressPoint = transform.position;
            return false;
        }

        if (Time.time - _progressSince < 0.8f) return false;
        bool stuck = Distance(_progressPoint) < _agent.speed * 0.2f;
        _tracking = false;
        return stuck;
    }

    bool WallBetween(Vector3 targetPos)
    {
        if (_ranged != null) return false;
        return Physics.Linecast(transform.position + Vector3.up * 1.1f, targetPos + Vector3.up * 1.1f, out RaycastHit hit, buildingMask, QueryTriggerInteraction.Ignore)
            && hit.collider.GetComponentInParent<BuildingHealth>() != null;
    }

    void StartSiegeAttack()
    {
        _nextAttack = Time.time + attackCooldown;
        _busyUntil = Time.time + attackDuration;
        _pendingHit = null;
        _pendingBuilding = _siege;
        photonView.RPC(nameof(RPC_Attack), RpcTarget.All);
        StartCoroutine(SiegeHitFallback(_siege));
    }

    IEnumerator SiegeHitFallback(BuildingHealth building)
    {
        yield return new WaitForSeconds(attackHitDelay);
        if (_pendingBuilding == building) ResolveHit();
    }

    void ResolveSiegeHit()
    {
        BuildingHealth building = _pendingBuilding;
        _pendingBuilding = null;
        if (_health.IsDead || building == null || !building.IsAlive) return;

        Vector3 point = building.ClosestPoint(transform.position + Vector3.up);
        if (_ranged != null) _ranged.FireAt(point, Damage);
        else if (Distance(point) <= attackRange + 0.75f) building.TakeLocalHit(Damage);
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

        if (_target != null && (_target.IsDead || !huntAnywhere && (Distance(_target.transform.position) > loseRange || Time.time > _seenUntil)))
            SetTarget(null);

        if (Time.time < _nextLook) return;
        _nextLook = Time.time + Random.Range(0.15f, 0.25f);

        NetworkHealth closest = _target;
        float best = float.MaxValue;
        if (_target != null)
        {
            best = Distance(_target.transform.position);
            if (IsVisible(_target)) _seenUntil = Time.time + memory;
        }

        foreach (NetworkHealth player in PlayerDeath.Players)
        {
            if (player == null || player.IsDead || player == _target) continue;

            float distance = Distance(player.transform.position);
            if (distance >= best || !huntAnywhere && !Notices(player, distance)) continue;
            best = distance;
            closest = player;
        }

        if (closest == _target) return;
        bool spotted = _target == null && !huntAnywhere;
        Alert(closest);
        if (spotted) CallOthers(closest);
    }

    void SetTarget(NetworkHealth target)
    {
        _target = target;
        _hasDestination = false;
        _nextSightCheck = 0f;
        if (_cover != null) _cover.Forget();
        if (_target == null) _hasSlot = false;
    }

    void Alert(NetworkHealth player)
    {
        SetTarget(player);
        _seenUntil = Time.time + memory;
    }

    void CallOthers(NetworkHealth player)
    {
        foreach (EnemyAI enemy in Active)
            if (enemy != this && enemy._target == null && !enemy._health.IsDead && Distance(enemy.transform.position) <= alertRadius) enemy.Alert(player);
    }

    bool Notices(NetworkHealth player, float distance)
    {
        bool crouched = player.TryGetComponent(out PlayerMovement movement) && movement.IsCrouching;
        if (distance > (crouched ? detectRange * crouchedSight : detectRange)) return false;

        Vector3 delta = player.transform.position - transform.position;
        delta.y = 0f;
        if (distance > (crouched ? hearRange * 0.5f : hearRange) && Vector3.Angle(transform.forward, delta) > viewAngle * 0.5f) return false;
        return IsVisible(player);
    }

    bool IsVisible(NetworkHealth player)
    {
        bool crouched = player.TryGetComponent(out PlayerMovement movement) && movement.IsCrouching;
        Vector3 eyes = transform.position + Vector3.up * (1.35f * transform.localScale.y);
        Vector3 body = player.transform.position + Vector3.up * (crouched ? 0.7f : 1.2f);
        return !Physics.Linecast(eyes, body, sightBlockers, QueryTriggerInteraction.Ignore);
    }

    void NoticeAttacker()
    {
        if (!photonView.IsMine || _target != null) return;

        NetworkHealth nearest = null;
        float best = 60f;
        foreach (NetworkHealth player in PlayerDeath.Players)
        {
            if (player == null || player.IsDead) continue;
            float distance = Distance(player.transform.position);
            if (distance >= best) continue;
            best = distance;
            nearest = player;
        }
        if (nearest == null) return;
        Alert(nearest);
        CallOthers(nearest);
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
        if (_ranged != null) _ranged.Aim(target);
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
        if (!ReferenceEquals(_pendingBuilding, null))
        {
            ResolveSiegeHit();
            return;
        }

        NetworkHealth target = _pendingHit;
        _pendingHit = null;
        if (_health.IsDead || target == null || target.IsDead) return;

        if (_ranged != null)
        {
            _ranged.Fire(target, Damage);
            return;
        }

        if (splashRadius > 0f) SplashHit(target);
        if (Reach(target) > attackRange + 0.75f) return;

        target.TakeEnemyHit(Damage, photonView);
    }

    void SplashHit(NetworkHealth target)
    {
        Vector3 center = transform.position + transform.forward * attackRange * 0.7f;
        foreach (NetworkHealth player in PlayerDeath.Players)
        {
            if (player == null || player.IsDead || player == target) continue;
            Vector3 delta = player.transform.position - center;
            delta.y = 0f;
            if (delta.magnitude <= splashRadius) player.TakeEnemyHit(Damage, photonView);
        }
    }

    [PunRPC]
    void RPC_Attack()
    {
        if (animator != null) animator.SetTrigger(AttackHash);
        if (_voice != null) _voice.Attack();
        if (_ranged == null && SoundLibrary.Instance != null) Sfx.Play(SoundLibrary.Instance.swing, transform.position + Vector3.up, 1f, 0.85f, Mathf.Max(0f, attackHitDelay - 0.12f));
    }

    void OnDamaged()
    {
        NoticeAttacker();
        if (_health.IsDead) return;

        Vector3 away = AwayFromAttacker();
        bool reacts = animator != null && canStagger && !IsSwinging();
        if (_flinch != null) _flinch.Play(away, reacts ? 0.5f : 1f);
        _push = away * knockback;
        if (!reacts) return;
        _staggerUntil = Time.time + staggerTime;
        animator.SetInteger(HitSideHash, PickSide(away));
        animator.SetTrigger(HitHash);
    }

    int PickSide(Vector3 away)
    {
        const int Left = 0, Right = 1, Belly = 2, Back = 3;
        float angle = Vector3.SignedAngle(transform.forward, -away, Vector3.up);
        if (Mathf.Abs(angle) > 115f) return Back;
        if (angle > 40f) return Right;
        if (angle < -40f) return Left;
        _lastSide = (_lastSide + Random.Range(1, 3)) % 3;
        return _lastSide == 0 ? Left : _lastSide == 1 ? Right : Belly;
    }

    Vector3 AwayFromAttacker()
    {
        Vector3 away = -transform.forward;
        float best = float.MaxValue;
        foreach (NetworkHealth player in PlayerDeath.Players)
        {
            if (player == null || player.IsDead) continue;
            Vector3 delta = transform.position - player.transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude >= best || delta.sqrMagnitude < 0.01f) continue;
            best = delta.sqrMagnitude;
            away = delta.normalized;
        }
        return away;
    }

    bool IsSwinging()
    {
        return animator.GetCurrentAnimatorStateInfo(0).shortNameHash == AttackState
            || animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).shortNameHash == AttackState;
    }

    void OnDied()
    {
        StopAllCoroutines();
        _target = null;
        _pendingHit = null;
        _pendingBuilding = null;
        _siege = null;
        if (_agent.enabled) _agent.enabled = false;
        foreach (Collider col in _colliders) col.enabled = false;
        if (animator != null)
        {
            animator.SetBool(DeadHash, true);
            for (int i = 1; i < animator.layerCount; i++) animator.SetLayerWeight(i, 0f);
        }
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
