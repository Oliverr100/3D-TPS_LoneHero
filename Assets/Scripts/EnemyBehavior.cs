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

    public State CurrentState { get; private set; } = State.Patrol;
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
        if (_locations.Count > 0)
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
                if (_locations.Count > 0 && !_agent.pathPending && _agent.remainingDistance < 0.5f)
                    MoveToNextPatrolLocation();
                if (_canSee) SetState(State.Alert);
                break;

            case State.Alert:
                _agent.isStopped = true;
                FacePlayer(10f);
                if (_stateTime >= AlertPause) SetState(State.Chase);
                break;

            case State.Chase:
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
                if (d > LoseRange || Time.time - _lastSeenTime > LoseTime) SetState(State.Search);
                break;

            case State.Search:
                _agent.speed = PatrolSpeed;
                _agent.stoppingDistance = 0f;
                if (_stateTime < 0.1f) _agent.destination = _lastSeenPos;
                if (_canSee) { SetState(State.Chase); break; }
                // look around at the last place the player was seen, then go back to patrolling
                if (!_agent.pathPending && _agent.remainingDistance < 1f)
                    transform.Rotate(0f, 120f * Time.deltaTime, 0f);
                if (_stateTime > 4.5f)
                {
                    SetState(State.Patrol);
                    if (_locations.Count > 0) MoveToNextPatrolLocation();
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

    void MoveToNextPatrolLocation()
    {
        if (_locations.Count == 0) return;

        _agent.destination = _locations[_locationIndex].position;

        _locationIndex = (_locationIndex + 1) % _locations.Count;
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
