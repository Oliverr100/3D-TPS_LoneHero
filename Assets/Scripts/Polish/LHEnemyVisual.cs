using UnityEngine;

/// <summary>
/// POLISH: how an enemy shows what it is doing: hovering, white flash when hit, a "!" when it
/// spots you and "?" when it loses you, red eyes while chasing, a lunge when attacking, and a
/// small health bar that appears after it gets hit.
/// </summary>
[RequireComponent(typeof(EnemyBehavior))]
public class LHEnemyVisual : MonoBehaviour
{
    [Tooltip("The part that bobs and tilts (the model). Leave empty for no hovering")]
    public Transform Body;
    public float HoverHeight = 0.18f;
    public float HoverSpeed = 2.4f;
    public float FlashTime = 0.1f;
    public Renderer[] EyeRenderers;
    public Color ChaseEyeColor = new Color(1f, 0.15f, 0.1f);
    public Transform HealthBar;
    public Transform HealthFill;
    public float IconHeight = 2.2f;

    private EnemyBehavior _enemy;
    private Renderer[] _renderers;
    private MaterialPropertyBlock _mpb;
    private Vector3 _bodyBasePos;
    private Quaternion _bodyBaseRot;
    private Vector3 _bodyBaseScale;
    private float _phase;
    private Vector3 _lastPos;
    private float _tilt;
    private float _barShowTime = -10f;
    private float _eyeGlow;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    void Awake()
    {
        _enemy = GetComponent<EnemyBehavior>();
        _mpb = new MaterialPropertyBlock();
        var list = new System.Collections.Generic.List<Renderer>();
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer) continue;
            if (HealthBar != null && r.transform.IsChildOf(HealthBar)) continue;
            list.Add(r);
        }
        _renderers = list.ToArray();
        if (Body != null)
        {
            _bodyBasePos = Body.localPosition;
            _bodyBaseRot = Body.localRotation;
            _bodyBaseScale = Body.localScale;
        }
        _phase = Random.value * 10f;
        _lastPos = transform.position;
        if (HealthBar != null) HealthBar.gameObject.SetActive(false);
    }

    void OnEnable()
    {
        _enemy.StateChanged += OnState;
        _enemy.Hit += OnHit;
        _enemy.Attacked += OnAttack;
    }

    void OnDisable()
    {
        _enemy.StateChanged -= OnState;
        _enemy.Hit -= OnHit;
        _enemy.Attacked -= OnAttack;
    }

    private void OnState(EnemyBehavior.State s)
    {
        Vector3 head = transform.position + Vector3.up * IconHeight;
        if (s == EnemyBehavior.State.Alert)
        {
            var t = LHFloatText.Spawn(head, "!", new Color(1f, 0.82f, 0.2f), 1.6f, 0.9f);
            t.Follow = true; t.FollowTarget = transform; t.FollowOffset = Vector3.up * IconHeight; t.Rise = 0.4f;
        }
        else if (s == EnemyBehavior.State.Search)
        {
            var t = LHFloatText.Spawn(head, "?", new Color(0.7f, 0.85f, 1f), 1.4f, 1.2f);
            t.Follow = true; t.FollowTarget = transform; t.FollowOffset = Vector3.up * IconHeight; t.Rise = 0.3f;
        }
    }

    private void OnHit()
    {
        _barShowTime = Time.time;
        if (HealthBar != null) HealthBar.gameObject.SetActive(true);
    }

    private void OnAttack() { }

    void LateUpdate()
    {
        float t = Time.time + _phase;
        float sinceHit = Time.time - _enemy.LastHitTime;
        float sinceAttack = Time.time - _enemy.LastAttackTime;

        // hover + lean in the direction it moves + squash when hit + lunge when attacking
        if (Body != null)
        {
            Vector3 vel = (transform.position - _lastPos) / Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 localVel = transform.InverseTransformDirection(vel);
            _tilt = Mathf.Lerp(_tilt, Mathf.Clamp(localVel.z * 2.2f, -12f, 14f), 1f - Mathf.Exp(-6f * Time.deltaTime));
            float hover = Mathf.Sin(t * HoverSpeed) * HoverHeight;
            float lunge = sinceAttack < 0.35f ? Mathf.Sin(sinceAttack / 0.35f * Mathf.PI) * 0.7f : 0f;
            if (_enemy.IsWindingUp) lunge -= 0.25f; // pulls back before striking
            Body.localPosition = _bodyBasePos + new Vector3(0f, hover, lunge);
            float squash = sinceHit < 0.2f ? Mathf.Sin(sinceHit / 0.2f * Mathf.PI) * 0.18f : 0f;
            Body.localScale = Vector3.Scale(_bodyBaseScale, new Vector3(1f + squash, 1f - squash, 1f + squash));
            float shake = _enemy.IsWindingUp ? Mathf.Sin(t * 60f) * 4f : 0f;
            Body.localRotation = _bodyBaseRot * Quaternion.Euler(_tilt + Mathf.Sin(t * 1.3f) * 2f, shake, Mathf.Sin(t * 1.7f) * 3f);
        }
        _lastPos = transform.position;

        // white flash when hit
        if (_mpb == null) _mpb = new MaterialPropertyBlock();
        bool flash = sinceHit < FlashTime;
        bool chasing = _enemy.CurrentState == EnemyBehavior.State.Chase || _enemy.CurrentState == EnemyBehavior.State.Alert;
        _eyeGlow = Mathf.MoveTowards(_eyeGlow, chasing ? (_enemy.IsWindingUp ? 2.2f : 1f) : 0f, Time.deltaTime * 8f);
        foreach (var r in _renderers)
        {
            if (r == null) continue;
            bool isEye = EyeRenderers != null && System.Array.IndexOf(EyeRenderers, r) >= 0;
            if (flash)
            {
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, Color.white);
                _mpb.SetColor(EmissionId, Color.white * 2f);
                r.SetPropertyBlock(_mpb);
            }
            else if (isEye && _eyeGlow > 0.01f)
            {
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionId, ChaseEyeColor * (2.5f * _eyeGlow * (0.8f + 0.2f * Mathf.Sin(t * 12f))));
                r.SetPropertyBlock(_mpb);
            }
            else
            {
                r.SetPropertyBlock(null);
            }
        }

        // health bar faces the camera, hides again a few seconds after the last hit
        if (HealthBar != null)
        {
            bool show = Time.time - _barShowTime < 3.5f;
            if (HealthBar.gameObject.activeSelf != show) HealthBar.gameObject.SetActive(show);
            if (show)
            {
                Camera cam = Camera.main;
                if (cam != null) HealthBar.rotation = Quaternion.LookRotation(HealthBar.position - cam.transform.position);
                if (HealthFill != null)
                {
                    float k = Mathf.Clamp01(_enemy.EnemyLives / (float)_enemy.MaxLives);
                    Vector3 s = HealthFill.localScale;
                    s.x = Mathf.Lerp(s.x, k, 1f - Mathf.Exp(-12f * Time.deltaTime));
                    HealthFill.localScale = s;
                    HealthFill.localPosition = new Vector3((s.x - 1f) * 0.5f, 0f, -0.01f);
                }
            }
        }
    }
}
