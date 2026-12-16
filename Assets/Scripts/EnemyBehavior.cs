using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;

public class EnemyBehavior : MonoBehaviour
{
    // =========================
    // Game Manager Reference
    // =========================
    private GameBehavior _gameManager;

    // =========================
    // Enemy HP System
    // =========================
    private int _enemyLives = 3;

    public int EnemyLives
    {
        get { return _enemyLives; }
        private set
        {
            _enemyLives = value;

            if (_enemyLives <= 0)
            {
                Die();
                Debug.Log("Enemy down!");
            }
        }
    }

    public int MaxLives => 3;

    // =========================
    // NavMesh Patrol System
    // =========================
    private NavMeshAgent _agent;

    public Transform PatrolRoute;

    private List<Transform> _locations = new List<Transform>();
    private int _locationIndex = 0;

    // Player reference
    private Transform _player;

    // ===== POLISH: senses, chasing and attacking =====
    public enum State { Patrol, Alert, Chase, Search, Dead }

    [Header("Polish - senses")]
    [Tooltip("How far the enemy can see the player (needs a clear line of sight)")]
    public float SightRange = 18f;
    [Tooltip("Field of view in degrees")]
    public float SightAngle = 140f;
    [Tooltip("Always notices the player this close, even from behind")]
    public float NoticeRange = 5f;
    [Tooltip("Gives up the chase beyond this distance...")]
    public float LoseRange = 30f;
    [Tooltip("...or after this many seconds without seeing the player")]
    public float LoseTime = 3.5f;
    [Tooltip("Hears gunshots this close and comes to look")]
    public float HearShotRange = 14f;

    [Header("Polish - movement")]
    public float PatrolSpeed = 3.5f;
    public float ChaseSpeed = 6.5f;
    public float AlertPause = 0.5f;

    [Header("Polish - attack")]
    public int Damage = 2;
    public float AttackRange = 2.4f;
    public float AttackCooldown = 1.8f;
    [Tooltip("Short warning before the hit lands - step away in time and it misses")]
    public float AttackWindup = 0.4f;
    public float Knockback = 7f;

    [Header("Polish - challenge mode (all off unless LHChallenge turns them on)")]
    [Tooltip("Turret drone: keeps its distance and fires slow glowing orbs you can dodge")]
    public bool Ranged;
    public float RangedPreferredDistance = 12f;
    public float RangedFireRange = 22f;
    [Tooltip("Charge-up time before an orb is fired (the drone shakes and glows)")]
    public float RangedWindup = 0.6f;
    public float RangedCooldown = 2.0f;
    public float OrbSpeed = 13f;
    public int OrbDamage = 1;
    public Color OrbColor = new Color(0.78f, 0.4f, 1f);

    public State CurrentState { get; private set; } = State.Patrol;
    /// <summary>True while an alarm tells this drone where the player is.</summary>
    public bool IsHunting => Time.time < _huntUntil;
    public float LastHitTime { get; private set; } = -10f;
    public float LastAttackTime { get; private set; } = -10f;
    public event System.Action<State> StateChanged;
    public event System.Action Hit;
    public event System.Action Attacked;
    public event System.Action WindingUp;
    public bool IsWindingUp => _windupEnd > 0f;
    private float _windupEnd = -1f;

    private float _stateTime;
    private float _lastSeenTime = -10f;
    private Vector3 _lastSeenPos;
    private float _nextSenseTime;
    private bool _canSee;
    private float _nextRepath;
    private int _lastShotsSeen;
    private Collider[] _myColliders;
    private Collider _playerCollider;
    private List<Vector3> _guardPoints;      // challenge mode: patrol a tight ring around a power cell
    private float _huntUntil = -1f;          // challenge mode: alarm - knows where the player is until then
    private bool _baseSaved;
    private float _baseChase, _baseCooldown, _baseRangedCooldown, _baseSight;
    private readonly RaycastHit[] _hits = new RaycastHit[12];

    void Start()
    {
        // Find Game Manager
        _gameManager = GameObject.Find("Game Manager")
                                 .GetComponent<GameBehavior>();

        // Setup NavMesh Agent
        _agent = GetComponent<NavMeshAgent>();

        // Find Player
        GameObject playerObj = GameObject.Find("Player");

        if (playerObj != null)
        {
            _player = playerObj.transform;
            _playerCollider = playerObj.GetComponent<Collider>();
        }

        // Setup patrol points
        if (PatrolRoute != null)
        {
            foreach (Transform child in PatrolRoute)
            {
                _locations.Add(child);
            }
        }

        _myColliders = GetComponentsInChildren<Collider>(true);
        _lastShotsSeen = GameBehavior.ShotsFired;
        if (_agent != null) _agent.speed = PatrolSpeed;

        // Start patrol
        if (HasPatrol && _agent != null && _agent.isActiveAndEnabled && _agent.isOnNavMesh)
        {
            MoveToNextPatrolLocation();
        }
    }

    void Update()
    {
        if (CurrentState == State.Dead) return;
        if (_agent == null || !_agent.isOnNavMesh) return;

        if (!GameBehavior.IsPlaying)
        {
            _agent.isStopped = true;
            return;
        }
        _agent.isStopped = false;
        _stateTime += Time.deltaTime;

        Sense();

        switch (CurrentState)
        {
            case State.Patrol:
                _agent.speed = PatrolSpeed;
                _agent.stoppingDistance = 0f;
                // Move to next waypoint when reaching current waypoint
                if (HasPatrol && !_agent.pathPending && _agent.remainingDistance < 0.5f)
                    MoveToNextPatrolLocation();
                if (_canSee || IsHunting) SetState(State.Alert);
                break;

            case State.Alert:
                _agent.isStopped = true;
                FacePlayer(10f);
                if (_stateTime >= AlertPause) SetState(State.Chase);
                break;

            case State.Chase:
                if (Ranged) { RangedChase(); break; }
                _agent.speed = ChaseSpeed;
                _agent.stoppingDistance = AttackRange * 0.6f;
                if (Time.time >= _nextRepath && _player != null)
                {
                    _agent.destination = _canSee ? _player.position : _lastSeenPos;
                    _nextRepath = Time.time + 0.2f;
                }
                float d = PlayerDistance();
                if (d <= AttackRange + 0.6f) FacePlayer(12f);
                if (_windupEnd > 0f)
                {
                    FacePlayer(14f);
                    if (Time.time >= _windupEnd)
                    {
                        _windupEnd = -1f;
                        if (d <= AttackRange + 0.6f) Attack();
                        else LastAttackTime = Time.time - AttackCooldown * 0.5f; // missed - try again a bit sooner
                    }
                }
                else if (d <= AttackRange && Time.time - LastAttackTime >= AttackCooldown)
                {
                    _windupEnd = Time.time + AttackWindup;
                    LHAudio.PlayAt("enemy_attack", transform.position, 0.9f);
                    WindingUp?.Invoke();
                }
                if (!IsHunting && (d > LoseRange || Time.time - _lastSeenTime > LoseTime)) SetState(State.Search);
                break;

            case State.Search:
                _agent.speed = PatrolSpeed;
                _agent.stoppingDistance = 0f;
                if (_stateTime < 0.1f) _agent.destination = _lastSeenPos;
                if (_canSee || IsHunting) { SetState(State.Chase); break; }
                // look around at the last place the player was seen, then go back to patrolling
                if (!_agent.pathPending && _agent.remainingDistance < 1f)
                    transform.Rotate(0f, 120f * Time.deltaTime, 0f);
                if (_stateTime > 4.5f)
                {
                    SetState(State.Patrol);
                    if (HasPatrol) MoveToNextPatrolLocation();
                }
                break;
        }
    }

    private void Sense()
    {
        if (_player == null) return;
        // a gunshot nearby makes the enemy come and look
        if (GameBehavior.ShotsFired != _lastShotsSeen)
        {
            _lastShotsSeen = GameBehavior.ShotsFired;
            if (CurrentState == State.Patrol && PlayerDistance() <= HearShotRange)
            {
                _lastSeenPos = _player.position;
                SetState(State.Search);
            }
        }
        if (Time.time < _huntUntil)
        {
            _lastSeenTime = Time.time;
            _lastSeenPos = _player.position;
        }
        if (Time.time < _nextSenseTime) return;
        _nextSenseTime = Time.time + 0.12f;

        float dist = PlayerDistance();
        bool see = false;
        if (dist <= NoticeRange) see = true;
        else if (dist <= SightRange)
        {
            Vector3 to = _player.position - transform.position;
            to.y = 0f;
            if (Vector3.Angle(transform.forward, to) <= SightAngle * 0.5f || CurrentState == State.Chase)
                see = LineOfSight();
        }
        _canSee = see;
        if (see)
        {
            _lastSeenTime = Time.time;
            _lastSeenPos = _player.position;
        }
    }

    private bool LineOfSight()
    {
        Vector3 eye = transform.position + Vector3.up * 0.6f;
        Vector3 target = _player.position + Vector3.up * 0.5f;
        Vector3 dir = target - eye;
        float len = dir.magnitude;
        int n = Physics.RaycastNonAlloc(eye, dir / len, _hits, len, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = _hits[i].collider;
            if (c.transform.IsChildOf(transform)) continue;
            if (c.transform.IsChildOf(_player)) continue;
            if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) continue;
            if (c.GetComponentInParent<EnemyBehavior>() != null) continue;
            return false; // something (tree, hill, wall) is in the way
        }
        return true;
    }

    private float PlayerDistance()
    {
        if (_player == null) return float.MaxValue;
        Vector3 d = _player.position - transform.position;
        d.y *= 0.5f;
        return d.magnitude;
    }

    private void FacePlayer(float speed)
    {
        if (_player == null) return;
        Vector3 to = _player.position - transform.position;
        to.y = 0f;
        if (to.sqrMagnitude < 0.01f) return;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 1f - Mathf.Exp(-speed * Time.deltaTime));
    }

    private void SetState(State s)
    {
        if (CurrentState == State.Dead || CurrentState == s) return;
        if (s == State.Alert || (s == State.Chase && CurrentState == State.Patrol))
        {
            LHAudio.PlayAt("enemy_alert", transform.position, 0.9f, 0.05f, 40f);
            if (s == State.Chase) s = State.Alert;
        }
        CurrentState = s;
        _stateTime = 0f;
        _windupEnd = -1f;
        StateChanged?.Invoke(s);
    }

    private void Attack()
    {
        LastAttackTime = Time.time;
        Attacked?.Invoke();
        if (_gameManager != null) _gameManager.DamagePlayer(Damage, transform.position, Knockback);
    }

    private bool HasPatrol => (_guardPoints != null && _guardPoints.Count > 0) || _locations.Count > 0;

    void MoveToNextPatrolLocation()
    {
        if (_guardPoints != null && _guardPoints.Count > 0)
        {
            _locationIndex %= _guardPoints.Count;
            _agent.destination = _guardPoints[_locationIndex];
            _locationIndex = (_locationIndex + 1) % _guardPoints.Count;
            return;
        }
        if (_locations.Count == 0) return;

        _agent.destination = _locations[_locationIndex].position;

        _locationIndex = (_locationIndex + 1) % _locations.Count;
    }

    // ------------------------------------------------------------------ challenge mode

    /// <summary>Challenge mode: patrol a tight ring around this point (a power cell) instead of the route.</summary>
    public void SetGuardPost(Vector3 center, float radius, int points = 6)
    {
        var list = new List<Vector3>();
        float start = Random.value * Mathf.PI * 2f;
        for (int i = 0; i < points; i++)
        {
            float a = start + i * Mathf.PI * 2f / points;
            Vector3 p = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
            if (NavMesh.SamplePosition(p, out NavMeshHit hit, 4f, NavMesh.AllAreas)) list.Add(hit.position);
        }
        if (list.Count == 0) return;
        _guardPoints = list;
        _locationIndex = 0;
        if (_agent == null) _agent = GetComponent<NavMeshAgent>();
        if (CurrentState == State.Patrol && _agent != null && _agent.isActiveAndEnabled && _agent.isOnNavMesh) MoveToNextPatrolLocation();
    }

    /// <summary>Challenge mode alarm: the drone knows where the player is for this many seconds.</summary>
    public void Hunt(float seconds)
    {
        if (CurrentState == State.Dead || _player == null) return;
        _huntUntil = Mathf.Max(_huntUntil, Time.time + seconds);
        _lastSeenPos = _player.position;
        _lastSeenTime = Time.time;
        if (CurrentState == State.Patrol || CurrentState == State.Search) SetState(State.Chase);
    }

    /// <summary>Challenge mode: every power cell taken makes the drones faster, quicker to attack and sharper-eyed.</summary>
    public void SetThreat(int level, float chasePerLevel, float cooldownMulPerLevel, float sightPerLevel)
    {
        if (!_baseSaved)
        {
            _baseSaved = true;
            _baseChase = ChaseSpeed;
            _baseCooldown = AttackCooldown;
            _baseRangedCooldown = RangedCooldown;
            _baseSight = SightRange;
        }
        float mul = Mathf.Pow(cooldownMulPerLevel, level);
        ChaseSpeed = _baseChase + chasePerLevel * level * (Ranged ? 0.5f : 1f);
        AttackCooldown = _baseCooldown * mul;
        RangedCooldown = _baseRangedCooldown * mul;
        SightRange = _baseSight + sightPerLevel * level;
    }

    private Vector3 MuzzlePos => transform.position + Vector3.up * 0.55f + transform.forward * 0.75f;

    private Vector3 PlayerAimPoint()
    {
        if (_playerCollider != null) return _playerCollider.bounds.center;
        return _player.position + Vector3.up * 0.5f;
    }

    /// <summary>Turret drone: get in range, keep some distance, charge up and fire an orb.</summary>
    private void RangedChase()
    {
        _agent.speed = ChaseSpeed;
        float d = PlayerDistance();
        bool inRange = _canSee && d <= RangedFireRange;
        if (Time.time >= _nextRepath && _player != null)
        {
            _nextRepath = Time.time + 0.25f;
            Vector3 target;
            if (!inRange)
            {
                target = _canSee ? _player.position : _lastSeenPos;
                _agent.stoppingDistance = 2f;
            }
            else if (d < RangedPreferredDistance - 3f)
            {
                Vector3 away = transform.position - _player.position;
                away.y = 0f;
                target = transform.position + away.normalized * 5f;
                _agent.stoppingDistance = 0.3f;
            }
            else
            {
                target = transform.position;
                _agent.stoppingDistance = 0f;
            }
            if (NavMesh.SamplePosition(target, out NavMeshHit hit, 3f, NavMesh.AllAreas)) _agent.destination = hit.position;
        }
        if (_canSee) FacePlayer(8f);

        if (_windupEnd > 0f)
        {
            FacePlayer(10f);
            float k = 1f - Mathf.Clamp01((_windupEnd - Time.time) / Mathf.Max(0.01f, RangedWindup));
            LHFx.Trail(MuzzlePos, OrbColor, Mathf.Lerp(0.35f, 1.1f, k));
            if (Time.time >= _windupEnd)
            {
                _windupEnd = -1f;
                LastAttackTime = Time.time;
                if (_canSee) FireOrb();
            }
        }
        else if (inRange && Time.time - LastAttackTime >= RangedCooldown)
        {
            _windupEnd = Time.time + RangedWindup;
            LHAudio.PlayAt("enemy_attack", transform.position, 0.8f, 0.05f, 50f);
            WindingUp?.Invoke();
        }
        if (!IsHunting && (d > LoseRange || Time.time - _lastSeenTime > LoseTime)) SetState(State.Search);
    }

    private void FireOrb()
    {
        Vector3 from = MuzzlePos;
        Vector3 dir = PlayerAimPoint() - from;
        if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
        dir.Normalize();
        LHOrb.Spawn(from, dir, OrbSpeed, OrbDamage, OrbColor, transform);
        LHFx.MuzzleFlash(from, dir, OrbColor);
        LHAudio.PlayAt("shoot", from, 0.75f, 0.08f, 55f);
        Attacked?.Invoke();
    }

    /// <summary>POLISH: a bullet hit this enemy.</summary>
    public void TakeHit(Vector3 point, Vector3 dir)
    {
        if (CurrentState == State.Dead) return;
        LastHitTime = Time.time;
        LHFx.HitSparks(point, dir, new Color(1f, 0.55f, 0.2f));
        LHAudio.PlayAt("enemy_hurt", point, 1f, 0.1f);
        CameraBehavior.Shake(0.06f);
        GameBehavior.ShotsHit++;
        // small knockback
        if (_agent != null && _agent.isOnNavMesh)
        {
            Vector3 push = dir;
            push.y = 0f;
            _agent.Move(push.normalized * 0.45f);
        }
        Hit?.Invoke();
        // getting shot always makes the enemy chase
        if (_player != null)
        {
            _lastSeenPos = _player.position;
            _lastSeenTime = Time.time;
        }
        if (CurrentState == State.Patrol || CurrentState == State.Search) SetState(State.Chase);

        EnemyLives -= 1;
        Debug.Log("Critical hit! Enemy lives: " + EnemyLives);
    }

    private void Die()
    {
        if (CurrentState == State.Dead) return;
        CurrentState = State.Dead;
        StateChanged?.Invoke(State.Dead);
        Vector3 p = transform.position + Vector3.up * 0.3f;
        LHFx.Explosion(p, 1f, new Color(1f, 0.45f, 0.15f));
        LHAudio.PlayAt("enemy_death", p, 1f, 0.05f, 60f);
        CameraBehavior.Shake(Mathf.Lerp(0.45f, 0.1f, Mathf.InverseLerp(5f, 30f, PlayerDistance())));
        var mats = new List<Material>();
        foreach (var r in GetComponentsInChildren<Renderer>())
            if (r.enabled && r.sharedMaterial != null && !(r is ParticleSystemRenderer) && !(r is TrailRenderer)) mats.Add(r.sharedMaterial);
        Collider[] ignore = _player != null ? _player.GetComponentsInChildren<Collider>() : null;
        LHFx.Debris(p, mats.ToArray(), 8, 7f, ignore);
        if (_gameManager != null) _gameManager.EnemyDefeated(this);
        Destroy(gameObject);
    }

    void OnTriggerEnter(Collider other)
    {
        // POLISH: the player is now attacked by distance (with a cooldown) in Update,
        // instead of losing 2 HP every time they touch the enemy's trigger.

        // =========================
        // Bullet hits enemy (backup check - bullets normally report hits themselves)
        // =========================
        if (other.gameObject.name == "Bullet(Clone)")
        {
            BulletBehavior b = other.GetComponent<BulletBehavior>();
            if (b != null && b.Spent) return;
            TakeHit(other.transform.position, other.transform.forward);
            Destroy(other.gameObject);
        }
    }

    void OnTriggerExit(Collider other)
    {
        // (chasing now ends by distance / losing sight, see Update)
    }
}
