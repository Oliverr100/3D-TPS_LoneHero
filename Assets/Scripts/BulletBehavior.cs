using UnityEngine;

public class BulletBehavior : MonoBehaviour
{
    public float OnscreenDelay = 3f;

    // ===== POLISH =====
    [Header("Polish")]
    public float ImpactSoundVolume = 0.5f;

    /// <summary>True once the bullet has hit something (it is about to disappear).</summary>
    public bool Spent { get; private set; }

    private Transform _owner;
    private Color _color = new Color(0.35f, 0.85f, 1f);
    private Rigidbody _rb;
    private Vector3 _lastPos;
    private readonly RaycastHit[] _hits = new RaycastHit[8];

    void Start()
    {
        Destroy(this.gameObject, OnscreenDelay);
        _rb = GetComponent<Rigidbody>();
        _lastPos = transform.position;
        if (_rb != null)
        {
            _rb.useGravity = false;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }
    }

    public void Init(Transform owner, Color color)
    {
        _owner = owner;
        _color = color;
        var trail = GetComponent<TrailRenderer>();
        if (trail != null)
        {
            trail.startColor = color;
            trail.endColor = new Color(color.r, color.g, color.b, 0f);
        }
    }

    // POLISH: check the path the bullet travelled each physics step, so fast bullets never pass through enemies
    void FixedUpdate()
    {
        if (Spent) return;
        Vector3 now = _rb != null ? _rb.position : transform.position;
        Vector3 delta = now - _lastPos;
        float dist = delta.magnitude;
        // look a little ahead too (the next step), so the hit happens before the physics engine bounces it
        Vector3 vel = _rb != null ? _rb.velocity : Vector3.zero;
        Vector3 dir = dist > 1e-4f ? delta / dist : (vel.sqrMagnitude > 0f ? vel.normalized : transform.forward);
        float len = dist + vel.magnitude * Time.fixedDeltaTime;
        if (len > 1e-4f)
        {
            int n = Physics.RaycastNonAlloc(_lastPos, dir, _hits, len, ~0, QueryTriggerInteraction.Collide);
            float best = float.MaxValue;
            int bestI = -1;
            for (int i = 0; i < n; i++)
            {
                Collider c = _hits[i].collider;
                if (c == null || c.transform.IsChildOf(transform)) continue;
                if (_owner != null && c.transform.IsChildOf(_owner)) continue;
                if (c.GetComponent<BulletBehavior>() != null) continue;
                if (c.gameObject.layer == 2) continue; // Ignore Raycast (map edges, debris)
                bool enemy = c.GetComponentInParent<EnemyBehavior>() != null;
                if (c.isTrigger && !enemy) continue;
                if (_hits[i].distance < best) { best = _hits[i].distance; bestI = i; }
            }
            if (bestI >= 0) { HitSomething(_hits[bestI].collider, _hits[bestI].point, _hits[bestI].normal, dir); return; }
        }
        _lastPos = now;
    }

    void OnCollisionEnter(Collision collision)
    {
        if (Spent) return;
        if (_owner != null && collision.transform.IsChildOf(_owner)) return;
        ContactPoint cp = collision.GetContact(0);
        HitSomething(collision.collider, cp.point, cp.normal, transform.forward);
    }

    private void HitSomething(Collider c, Vector3 point, Vector3 normal, Vector3 dir)
    {
        Spent = true;
        EnemyBehavior enemy = c != null ? c.GetComponentInParent<EnemyBehavior>() : null;
        if (enemy != null)
        {
            enemy.TakeHit(point, dir);
        }
        else
        {
            LHFx.Impact(point, normal, _color);
            LHAudio.PlayAt("impact", point, ImpactSoundVolume, 0.12f, 35f);
        }
        // stop, hide the ball, let the trail fade out
        var col = GetComponent<Collider>();
        if (col != null) col.enabled = false;
        if (_rb != null) { _rb.velocity = Vector3.zero; _rb.isKinematic = true; }
        transform.position = point;
        var r = GetComponent<Renderer>();
        if (r != null) r.enabled = false;
        var trail = GetComponent<TrailRenderer>();
        if (trail != null) trail.emitting = false;
        Destroy(gameObject, trail != null ? trail.time : 0f);
    }
}
