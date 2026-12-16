using UnityEngine;

/// <summary>
/// POLISH (challenge mode): the slow glowing ball a turret drone fires. It flies in a straight line,
/// so stepping sideways dodges it. Hitting the player costs health; hitting anything else pops it.
/// </summary>
public class LHOrb : MonoBehaviour
{
    public float Speed = 13f;
    public int Damage = 2;
    public float Life = 4f;
    public float Radius = 0.3f;
    public Color Color = new Color(0.78f, 0.4f, 1f);

    private Transform _owner;
    private Transform _player;
    private Collider _playerCollider;
    private Vector3 _dir;
    private float _age;
    private Transform _glow, _core;
    private Light _light;
    private bool _done;

    private static Mesh _quad, _sphere;
    private static Material _mat, _coreMat;
    private static readonly RaycastHit[] _hits = new RaycastHit[8];
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    /// <summary>Counters for the test report (orbs fired / orbs that hit the player).</summary>
    public static int Fired, Hits;

    public static LHOrb Spawn(Vector3 pos, Vector3 dir, float speed, int damage, Color color, Transform owner)
    {
        Fired++;
        var go = new GameObject("Turret Orb");
        go.transform.position = pos;
        var orb = go.AddComponent<LHOrb>();
        orb.Speed = speed;
        orb.Damage = damage;
        orb.Color = color;
        orb._owner = owner;
        orb._dir = dir.normalized;
        orb.Build();
        return orb;
    }

    private void Build()
    {
        GameObject p = GameObject.Find("Player");
        if (p != null)
        {
            _player = p.transform;
            _playerCollider = p.GetComponent<Collider>();
        }
        if (_mat == null) _mat = Resources.Load<Material>("LHFx/fx_add_soft");
        if (_coreMat == null) _coreMat = Resources.Load<Material>("LHFx/fx_orb_core");
        if (_quad == null) _quad = MakeQuad();
        if (_sphere == null)
        {
            // borrow Unity's sphere mesh once
            GameObject s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _sphere = s.GetComponent<MeshFilter>().sharedMesh;
            Destroy(s);
        }
        _glow = Sprite("Glow", 1.9f, Color);
        // a solid bright ball in the middle so the orb is easy to see in daylight
        var core = new GameObject("Core");
        core.transform.SetParent(transform, false);
        core.transform.localScale = Vector3.one * 0.5f;
        core.AddComponent<MeshFilter>().sharedMesh = _sphere;
        var cr = core.AddComponent<MeshRenderer>();
        cr.sharedMaterial = _coreMat != null ? _coreMat : _mat;
        cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _core = core.transform;
        _light = gameObject.AddComponent<Light>();
        _light.type = LightType.Point;
        _light.color = Color;
        _light.range = 6f;
        _light.intensity = 4f;
        _light.shadows = LightShadows.None;
    }

    private Transform Sprite(string name, float size, Color c)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localScale = Vector3.one * size;
        go.AddComponent<MeshFilter>().sharedMesh = _quad;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = _mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        var mpb = new MaterialPropertyBlock();
        mpb.SetColor(BaseColorId, c);
        r.SetPropertyBlock(mpb);
        return go.transform;
    }

    private static Mesh MakeQuad()
    {
        var m = new Mesh { name = "LH Orb Quad" };
        m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
        m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
        m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        m.RecalculateBounds();
        return m;
    }

    void Update()
    {
        if (_done) return;
        GameBehavior gm = GameBehavior.Instance;
        if (gm != null && gm.IsOver) { Pop(false); return; }
        if (!GameBehavior.IsPlaying) return;

        float dt = Time.deltaTime;
        _age += dt;
        if (_age > Life) { Pop(false); return; }

        Vector3 from = transform.position;
        float len = Speed * dt;
        int n = Physics.SphereCastNonAlloc(from, Radius, _dir, _hits, len, ~(1 << 2), QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        Collider bestC = null;
        for (int i = 0; i < n; i++)
        {
            Collider c = _hits[i].collider;
            if (c == null) continue;
            if (_owner != null && c.transform.IsChildOf(_owner)) continue;
            if (c.GetComponentInParent<EnemyBehavior>() != null) continue;
            if (c.GetComponent<BulletBehavior>() != null) continue;
            bool player = IsPlayer(c);
            if (!player && c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) continue; // flying debris
            if (_hits[i].distance < best) { best = _hits[i].distance; bestC = c; }
        }
        if (bestC != null)
        {
            transform.position = from + _dir * best;
            if (IsPlayer(bestC)) HitPlayer();
            else Pop(true);
            return;
        }
        transform.position = from + _dir * len;

        // a close shave still counts (the player's collider can be thinner than the robot looks)
        if (_playerCollider != null)
        {
            Vector3 c = _playerCollider.bounds.center;
            Vector3 ext = _playerCollider.bounds.extents;
            Vector3 d = transform.position - c;
            if (Mathf.Abs(d.y) < ext.y + Radius * 0.5f && new Vector2(d.x, d.z).magnitude < Mathf.Max(ext.x, ext.z) + Radius * 0.6f)
            {
                HitPlayer();
                return;
            }
        }
        LHFx.Trail(transform.position, Color, 0.75f);
    }

    void LateUpdate()
    {
        if (_done) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        Quaternion face = Quaternion.LookRotation(transform.position - cam.transform.position);
        float pulse = 1f + 0.15f * Mathf.Sin(Time.time * 25f);
        if (_glow != null) { _glow.rotation = face; _glow.localScale = Vector3.one * 1.9f * pulse; }
        if (_core != null) _core.localScale = Vector3.one * 0.5f * (1f + 0.1f * Mathf.Sin(Time.time * 31f));
        if (_light != null) _light.intensity = 4f * pulse;
    }

    private bool IsPlayer(Collider c)
    {
        return _player != null && (c.transform == _player || c.transform.IsChildOf(_player) || (c.attachedRigidbody != null && c.attachedRigidbody.transform == _player));
    }

    private void HitPlayer()
    {
        Hits++;
        GameBehavior gm = GameBehavior.Instance;
        if (gm != null) gm.DamagePlayer(Damage, transform.position - _dir * 2f, 4f);
        Pop(true);
    }

    private void Pop(bool burst)
    {
        if (_done) return;
        _done = true;
        if (burst)
        {
            LHFx.HitSparks(transform.position, _dir, Color);
            LHAudio.PlayAt("impact", transform.position, 0.6f, 0.1f, 35f);
        }
        Destroy(gameObject);
    }
}
