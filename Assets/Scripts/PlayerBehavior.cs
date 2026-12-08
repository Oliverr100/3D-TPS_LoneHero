using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MyPlayerBehaviour : MonoBehaviour
{
    // Movement vars
    public float MoveSpeed = 10f;
    public float JumpVelocity = 5f;

    private float _vInput;
    private bool _isJumping;
    private Rigidbody _rb;

    // Ground check vars
    public bool IsOnGround = true;
    public float GroundCheckRadius = 0.3f;
    public LayerMask GroundLayer;

    // Shooting vars
    public GameObject Bullet;
    public float BulletSpeed = 100f;
    private bool _isShooting;

    // ===== POLISH =====
    [Header("Polish - movement")]
    [Tooltip("A/D now walk sideways")]
    public float StrafeFactor = 0.85f;
    public float BackwardFactor = 0.7f;
    [Tooltip("Hold Left Shift to run faster")]
    public float SprintMultiplier = 1.4f;
    public float GroundAcceleration = 70f;
    public float AirAcceleration = 18f;
    [Tooltip("Extra gravity while falling, so jumps feel less floaty")]
    public float FallGravityMultiplier = 1.8f;
    [Tooltip("You can still jump this long after walking off a ledge")]
    public float CoyoteTime = 0.12f;
    [Tooltip("A jump pressed this long before landing still happens")]
    public float JumpBuffer = 0.12f;
    public KeyCode JumpKey = KeyCode.Space;
    public KeyCode AltJumpKey = KeyCode.J;
    [Tooltip("If the player falls below this height they are put back at the start")]
    public float FallRespawnY = -25f;

    [Header("Polish - shooting")]
    [Tooltip("Left mouse button shoots (hold to keep firing)")]
    public bool ShootWithMouse = true;
    [Tooltip("Also shoot with this key (set to None to turn off)")]
    public KeyCode ShootKey = KeyCode.None;
    public float FireCooldown = 0.17f;
    public Transform Muzzle;
    public Color ShotColor = new Color(0.35f, 0.85f, 1f);

    [Header("Polish - feet")]
    public float StepInterval = 0.38f;

    public bool IsSprinting { get; private set; }
    public Vector3 PlanarVelocity { get; private set; }
    public float LastShotTime { get; private set; } = -10f;
    public float LastLandTime { get; private set; } = -10f;
    public float LastHurtTime { get; private set; } = -10f;
    public float LandImpact { get; private set; }

    private Collider[] _myColliders;
    private CapsuleCollider _capsule;
    private float _lastGroundedTime = -10f;
    private float _jumpPressedTime = -10f;
    private float _nextFireTime;
    private float _stepTimer;
    private bool _wasGrounded = true;
    private float _lowestVy;
    private Vector3 _spawnPos;
    private Quaternion _spawnRot;
    private readonly Collider[] _overlap = new Collider[12];

    void Start()
    {
        _rb = GetComponent<Rigidbody>();
        _capsule = GetComponent<CapsuleCollider>();
        _myColliders = GetComponentsInChildren<Collider>(true);
        _spawnPos = transform.position;
        _spawnRot = transform.rotation;
        if (_rb != null)
        {
            _rb.freezeRotation = true;
            _rb.interpolation = RigidbodyInterpolation.None;
        }
    }

    void Update()
    {
        bool playing = GameBehavior.IsPlaying;

        // Forward / backward movement (kept for compatibility)
        _vInput = Input.GetAxis("Vertical") * MoveSpeed;

        // Check if player is touching ground
        // POLISH: the old CheckSphere also touched the player's own collider, so you could jump in mid-air
        IsOnGround = CheckGround();
        if (IsOnGround) _lastGroundedTime = Time.time;

        // Jump
        if (playing && (Input.GetKeyDown(JumpKey) || Input.GetKeyDown(AltJumpKey)))
            _jumpPressedTime = Time.time;
        if (Time.time - _jumpPressedTime <= JumpBuffer && Time.time - _lastGroundedTime <= CoyoteTime && !_isJumping)
        {
            _isJumping = true;
            _jumpPressedTime = -10f;
            _lastGroundedTime = -10f;
        }

        // Shoot
        bool aimLocked = Cursor.lockState == CursorLockMode.Locked;
        bool wantsShoot = (ShootWithMouse && aimLocked && Input.GetMouseButton(0)) || (ShootKey != KeyCode.None && Input.GetKey(ShootKey));
        if (playing && wantsShoot && Time.time >= _nextFireTime)
        {
            _isShooting = true;
            _nextFireTime = Time.time + FireCooldown;
        }

        IsSprinting = playing && IsOnGround && Input.GetKey(KeyCode.LeftShift) && Input.GetAxisRaw("Vertical") > 0.1f;
        CameraBehavior.SetSprint(IsSprinting ? 1f : 0f);

        // landing feel
        if (!_wasGrounded && IsOnGround)
        {
            float impact = Mathf.Clamp01((-_lowestVy - 2f) / 10f);
            if (-_lowestVy > 2.5f)
            {
                LandImpact = impact;
                LastLandTime = Time.time;
                LHAudio.Play("land", 0.6f + impact * 0.6f);
                LHFx.Dust(FeetPosition(), 1f + impact * 3f);
                CameraBehavior.Shake(0.05f + impact * 0.25f);
            }
            _lowestVy = 0f;
        }
        if (!IsOnGround && _rb != null) _lowestVy = Mathf.Min(_lowestVy, _rb.velocity.y);
        _wasGrounded = IsOnGround;

        // footsteps
        float speed = PlanarVelocity.magnitude;
        if (IsOnGround && speed > 1.5f)
        {
            _stepTimer -= Time.deltaTime * Mathf.Clamp(speed / MoveSpeed, 0.5f, 1.6f);
            if (_stepTimer <= 0f)
            {
                _stepTimer = StepInterval;
                LHAudio.Play("step" + Random.Range(1, 5), IsSprinting ? 0.8f : 0.55f, 0.1f);
                if (IsSprinting) LHFx.Dust(FeetPosition(), 0.4f);
            }
        }
        else _stepTimer = Mathf.Min(_stepTimer, 0.08f);

        // fell out of the world: back to the start
        if (transform.position.y < FallRespawnY) Respawn();

        if (_isShooting && playing) Shoot();
        _isShooting = false;
    }

    private bool CheckGround()
    {
        Vector3 feet;
        float r;
        if (_capsule != null)
        {
            Vector3 c = transform.TransformPoint(_capsule.center);
            float half = Mathf.Max(_capsule.radius, _capsule.height * 0.5f) * transform.lossyScale.y;
            r = _capsule.radius * 0.9f * transform.lossyScale.x;
            feet = c + Vector3.down * (half - r + 0.12f);
        }
        else
        {
            feet = transform.position;
            r = GroundCheckRadius;
        }
        int mask = GroundLayer.value == 0 ? ~0 : (GroundLayer.value | 1);
        int n = Physics.OverlapSphereNonAlloc(feet, r, _overlap, mask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider col = _overlap[i];
            if (col.transform.IsChildOf(transform)) continue;
            if (col.attachedRigidbody != null && !col.attachedRigidbody.isKinematic) continue;
            return true;
        }
        return false;
    }

    public Vector3 FeetPosition()
    {
        if (_capsule == null) return transform.position;
        Vector3 c = transform.TransformPoint(_capsule.center);
        return c + Vector3.down * (_capsule.height * 0.5f * transform.lossyScale.y - 0.05f);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(
            transform.position,
            GroundCheckRadius
        );
    }

    void FixedUpdate()
    {
        if (_rb == null) return;
        bool playing = GameBehavior.IsPlaying;

        // POLISH: W/S forward-back plus A/D sideways, with acceleration, using the rigidbody's velocity
        float v = playing ? Input.GetAxisRaw("Vertical") : 0f;
        float h = playing ? Input.GetAxisRaw("Horizontal") : 0f;
        Vector3 wish = transform.forward * v * (v < 0f ? BackwardFactor : 1f) + transform.right * h * StrafeFactor;
        if (wish.sqrMagnitude > 1f) wish.Normalize();
        float speed = MoveSpeed * (IsSprinting ? SprintMultiplier : 1f);
        Vector3 target = wish * speed;

        Vector3 vel = _rb.velocity;
        Vector3 planar = new Vector3(vel.x, 0f, vel.z);
        bool stunned = Time.time - LastHurtTime < 0.25f;
        float accel = (IsOnGround ? GroundAcceleration : AirAcceleration) * (stunned ? 0.15f : 1f);
        planar = Vector3.MoveTowards(planar, target, accel * Time.fixedDeltaTime);
        vel.x = planar.x;
        vel.z = planar.z;

        // Jump
        if (_isJumping)
        {
            vel.y = JumpVelocity;
            _isJumping = false;
            LHAudio.Play("jump", 0.7f);
            LHFx.Dust(FeetPosition(), 0.6f);
        }

        // snappier falling
        if (vel.y < 0f) vel += Physics.gravity * (FallGravityMultiplier - 1f) * Time.fixedDeltaTime;

        _rb.velocity = vel;
        PlanarVelocity = planar;
    }

    private void Shoot()
    {
        if (Bullet == null) return;
        Vector3 spawnPos = Muzzle != null ? Muzzle.position : transform.position + transform.forward * 1f;

        // POLISH: fly towards whatever is under the crosshair
        Vector3 aim = CameraBehavior.AimPoint;
        Vector3 dir = aim - spawnPos;
        if (dir.sqrMagnitude < 4f || Vector3.Dot(dir, transform.forward) < 0f) dir = Camera.main != null ? Camera.main.transform.forward : transform.forward;
        dir.Normalize();

        GameObject newBullet = Instantiate(Bullet, spawnPos, Quaternion.LookRotation(dir));
        BulletBehavior bb = newBullet.GetComponent<BulletBehavior>();
        if (bb != null) bb.Init(transform, ShotColor);
        Collider bc = newBullet.GetComponent<Collider>();
        if (bc != null) foreach (Collider c in _myColliders) if (c != null) Physics.IgnoreCollision(bc, c);

        Rigidbody bulletRB = newBullet.GetComponent<Rigidbody>();
        if (bulletRB != null) bulletRB.velocity = dir * BulletSpeed;

        LastShotTime = Time.time;
        LHFx.MuzzleFlash(spawnPos, dir, ShotColor);
        LHAudio.Play("shoot", 0.55f, 0.07f);
        CameraBehavior.Kick(0.7f, Random.Range(-0.25f, 0.25f), 1.2f);
        CameraBehavior.Shake(0.04f);
        GameBehavior.ShotsFired++;
    }

    /// <summary>Called by GameBehavior when an enemy hurts the player.</summary>
    public void OnHurt(Vector3 from, float knockback)
    {
        LastHurtTime = Time.time;
        if (_rb == null) return;
        Vector3 away = transform.position - from;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = -transform.forward;
        away.Normalize();
        _rb.velocity = away * knockback + Vector3.up * knockback * 0.45f;
    }

    public void Respawn()
    {
        if (_rb != null) _rb.velocity = Vector3.zero;
        transform.SetPositionAndRotation(_spawnPos, _spawnRot);
        if (CameraBehavior.Instance != null) CameraBehavior.Instance.SnapTo(_spawnRot.eulerAngles.y, 8f);
        CameraBehavior.Shake(0.3f);
        GameBehavior gm = GameBehavior.Instance;
        if (gm != null) gm.ShowMessage("Careful! You fell off the map.");
    }
}
