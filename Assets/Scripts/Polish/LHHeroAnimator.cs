using UnityEngine;

/// <summary>
/// POLISH: animates the robot hero in code (the model has no animations): walking legs and arms,
/// leaning into movement, a bouncy antenna, tucked legs in the air, a squash on landing,
/// gun recoil, and blinking after getting hit.
/// Parts are found by name: leg-left, leg-right, torso, arm-left, arm-right, antenna.
/// </summary>
public class LHHeroAnimator : MonoBehaviour
{
    public MyPlayerBehaviour Player;
    public float StrideSpeed = 1.6f;
    public float LegSwing = 38f;
    public float ArmSwing = 22f;
    public float MaxLean = 9f;
    public Color HurtColor = new Color(1f, 0.3f, 0.3f);

    private Transform _legL, _legR, _torso, _armL, _armR, _antenna;
    private Quaternion _legLRot, _legRRot, _armLRot, _armRRot, _antennaRot, _rootRot;
    private Vector3 _torsoPos, _rootScale;
    private Rigidbody _rb;
    private float _phase, _move, _air;
    private Vector2 _lean;
    private Vector2 _antennaAngle, _antennaVel;
    private Vector3 _lastVel;
    private Renderer[] _renderers;
    private MaterialPropertyBlock _mpb;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    void Start()
    {
        if (Player == null) Player = GetComponentInParent<MyPlayerBehaviour>();
        _rb = Player != null ? Player.GetComponent<Rigidbody>() : null;
        _legL = Find("leg-left"); _legR = Find("leg-right"); _torso = Find("torso");
        _armL = Find("arm-left"); _armR = Find("arm-right"); _antenna = Find("antenna");
        if (_legL) _legLRot = _legL.localRotation;
        if (_legR) _legRRot = _legR.localRotation;
        if (_armL) _armLRot = _armL.localRotation;
        if (_armR) _armRRot = _armR.localRotation;
        if (_antenna) _antennaRot = _antenna.localRotation;
        if (_torso) _torsoPos = _torso.localPosition;
        _rootRot = transform.localRotation;
        _rootScale = transform.localScale;
        _renderers = GetComponentsInChildren<Renderer>();
        _mpb = new MaterialPropertyBlock();
    }

    private Transform Find(string n)
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            if (t.name == n) return t;
        return null;
    }

    void LateUpdate()
    {
        if (Player == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Vector3 planar = Player.PlanarVelocity;
        Vector3 local = Player.transform.InverseTransformDirection(planar);
        float speed = planar.magnitude;
        bool grounded = Player.IsOnGround;
        float vy = _rb != null ? _rb.velocity.y : 0f;

        _move = Mathf.MoveTowards(_move, grounded ? Mathf.Clamp01(speed / Player.MoveSpeed) : 0f, dt * 5f);
        _air = Mathf.MoveTowards(_air, grounded ? 0f : 1f, dt * 8f);
        _phase += dt * StrideSpeed * Mathf.Max(speed, 0.001f) * (Player.IsSprinting ? 0.9f : 1f);

        float s = Mathf.Sin(_phase);
        // legs: walk swing, tucked while in the air
        float legA = s * LegSwing * _move;
        if (_legL) _legL.localRotation = _legLRot * Quaternion.Euler(legA - 28f * _air, 0f, 0f);
        if (_legR) _legR.localRotation = _legRRot * Quaternion.Euler(-legA + 12f * _air, 0f, 0f);

        // left arm swings opposite to the left leg, flaps up in the air
        if (_armL) _armL.localRotation = _armLRot * Quaternion.Euler(0f, s * ArmSwing * _move, 35f * _air);

        // right arm holds the blaster forward, kicks back when shooting
        float sinceShot = Time.time - Player.LastShotTime;
        float recoil = sinceShot < 0.12f ? (1f - sinceShot / 0.12f) : 0f;
        if (_armR) _armR.localRotation = _armRRot * Quaternion.Euler(-recoil * 18f, -8f + recoil * 6f, -15f * _air);

        // torso bob while walking, breathing while idle
        if (_torso)
            _torso.localPosition = _torsoPos + Vector3.up * (Mathf.Abs(Mathf.Cos(_phase)) * 0.035f * _move + Mathf.Sin(Time.time * 2f) * 0.006f * (1f - _move));

        // whole body leans into the movement
        Vector2 wantLean = new Vector2(Mathf.Clamp(local.z * 0.9f, -MaxLean * 0.5f, MaxLean), Mathf.Clamp(-local.x * 0.9f, -MaxLean, MaxLean));
        _lean = Vector2.Lerp(_lean, wantLean, 1f - Mathf.Exp(-8f * dt));
        transform.localRotation = _rootRot * Quaternion.Euler(_lean.x, 0f, _lean.y);

        // squash when landing, stretch when going up fast
        float sinceLand = Time.time - Player.LastLandTime;
        float squash = sinceLand < 0.22f ? Mathf.Sin(sinceLand / 0.22f * Mathf.PI) * (0.12f + 0.2f * Player.LandImpact) : 0f;
        float stretch = !grounded ? Mathf.Clamp(vy * 0.012f, -0.05f, 0.08f) : 0f;
        float sy = 1f - squash + stretch;
        float sxz = 1f + squash * 0.6f - stretch * 0.5f;
        transform.localScale = Vector3.Scale(_rootScale, new Vector3(sxz, sy, sxz));

        // antenna: a little spring that reacts to speeding up / slowing down
        Vector3 vel = _rb != null ? _rb.velocity : planar;
        Vector3 accel = (vel - _lastVel) / dt;
        _lastVel = vel;
        Vector3 la = Player.transform.InverseTransformDirection(accel);
        Vector2 force = new Vector2(-la.z, la.x) * 0.25f + new Vector2(0f, 0f);
        _antennaVel += (force - _antennaAngle * 90f) * dt - _antennaVel * 8f * dt;
        _antennaAngle += _antennaVel * dt;
        _antennaAngle = Vector2.ClampMagnitude(_antennaAngle, 0.6f);
        if (_antenna) _antenna.localRotation = _antennaRot * Quaternion.Euler(_antennaAngle.x * Mathf.Rad2Deg, 0f, _antennaAngle.y * Mathf.Rad2Deg);

        // blink + red tint after getting hurt
        float sinceHurt = Time.time - (GameBehavior.Instance != null ? GameBehavior.Instance.LastHurtTime : -10f);
        float inv = GameBehavior.Instance != null ? GameBehavior.Instance.HurtInvincibility : 0.9f;
        bool hurt = sinceHurt < inv && !(GameBehavior.Instance != null && GameBehavior.Instance.IsOver);
        bool visible = !hurt || Mathf.Repeat(sinceHurt * 14f, 1f) > 0.35f;
        foreach (var r in _renderers)
        {
            if (r == null) continue;
            r.enabled = visible;
            if (hurt && sinceHurt < 0.2f)
            {
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, HurtColor);
                r.SetPropertyBlock(_mpb);
            }
            else r.SetPropertyBlock(null);
        }
    }
}
