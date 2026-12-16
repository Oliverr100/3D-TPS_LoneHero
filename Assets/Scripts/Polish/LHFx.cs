using UnityEngine;

/// <summary>
/// POLISH: all the little particle effects (muzzle flash, sparks, explosions, pickup sparkles, dust).
/// Each kind of particle is one world-space particle system that we "emit" into, so effects are cheap.
/// Materials come from Assets/Polish/Resources/LHFx (made by Tools > Polish > Apply Game Feel).
/// </summary>
public static class LHFx
{
    private static LHFxHost _host;
    private static ParticleSystem _flash, _spark, _glow, _smoke, _star, _ring, _dust;

    public static LHFxHost Host
    {
        get
        {
            if (_host == null)
            {
                var go = new GameObject("LH Effects");
                _host = go.AddComponent<LHFxHost>();
                Build();
            }
            return _host;
        }
    }

    private static Material Mat(string name)
    {
        Material m = Resources.Load<Material>("LHFx/" + name);
        if (m == null) Debug.LogWarning("[Polish] Missing effect material LHFx/" + name + " - run Tools > Polish > Apply Game Feel.");
        return m;
    }

    private static void Build()
    {
        Material add = Mat("fx_add_soft"), streak = Mat("fx_add_streak"), smoke = Mat("fx_alpha_smoke"),
                 star = Mat("fx_add_star"), ring = Mat("fx_add_ring");
        AnimationCurve shrink = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        AnimationCurve pop = new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0f));
        AnimationCurve grow = new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.4f));
        AnimationCurve expand = new AnimationCurve(new Keyframe(0f, 0.15f, 0f, 3f), new Keyframe(1f, 1f));

        _flash = Make("flash", add, ParticleSystemRenderMode.Billboard, 0f, 0f, shrink, 0.8f);
        _spark = Make("sparks", streak, ParticleSystemRenderMode.Stretch, 1.4f, 2.5f, shrink, 1f);
        _glow = Make("glow", add, ParticleSystemRenderMode.Billboard, 0f, 3f, pop, 0.9f);
        _smoke = Make("smoke", smoke, ParticleSystemRenderMode.Billboard, -0.08f, 2.2f, grow, 0.75f);
        _star = Make("stars", star, ParticleSystemRenderMode.Billboard, 0.25f, 2.2f, shrink, 1f);
        _ring = Make("ring", ring, ParticleSystemRenderMode.HorizontalBillboard, 0f, 0f, expand, 1f);
        _dust = Make("dust", smoke, ParticleSystemRenderMode.Billboard, -0.02f, 4f, grow, 0.6f);
    }

    private static ParticleSystem Make(string name, Material mat, ParticleSystemRenderMode mode, float gravity, float drag, AnimationCurve size, float alphaStart)
    {
        var go = new GameObject("FX " + name);
        go.transform.SetParent(_host.transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.duration = 1f;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 600;
        main.gravityModifier = gravity;
        main.startSpeed = 0f;
        main.startLifetime = 1f;
        main.startSize = 1f;
        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, size);
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(alphaStart, 0f), new GradientAlphaKey(alphaStart, 0.35f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        if (drag > 0f)
        {
            var lim = ps.limitVelocityOverLifetime;
            lim.enabled = true;
            lim.limit = 1000f;
            lim.drag = drag;
        }
        var rot = ps.rotationOverLifetime;
        rot.enabled = mode == ParticleSystemRenderMode.Billboard;
        rot.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = mode;
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.sortingFudge = mode == ParticleSystemRenderMode.HorizontalBillboard ? 10f : 0f;
        if (mode == ParticleSystemRenderMode.Stretch)
        {
            r.velocityScale = 0.035f;
            r.lengthScale = 1.2f;
        }
        r.maxParticleSize = 3f;
        ps.Play();
        return ps;
    }

    private static void Emit(ParticleSystem ps, Vector3 pos, Vector3 vel, float size, float life, Color c)
    {
        if (ps == null) return;
        var ep = new ParticleSystem.EmitParams
        {
            position = pos,
            velocity = vel,
            startSize = size,
            startLifetime = life,
            startColor = c,
            rotation = Random.Range(0f, 360f),
            applyShapeToPosition = false
        };
        ps.Emit(ep, 1);
    }

    private static Vector3 Cone(Vector3 dir, float spreadDegrees)
    {
        if (dir.sqrMagnitude < 1e-6f) dir = Vector3.up;
        Quaternion q = Quaternion.LookRotation(dir.normalized);
        Vector2 r = Random.insideUnitCircle * Mathf.Tan(spreadDegrees * Mathf.Deg2Rad);
        return (q * new Vector3(r.x, r.y, 1f)).normalized;
    }

    // ------------------------------------------------------------------ effects

    public static void MuzzleFlash(Vector3 pos, Vector3 dir, Color color)
    {
        var h = Host;
        Emit(_flash, pos, Vector3.zero, 1.3f, 0.09f, color);
        Emit(_flash, pos + dir * 0.35f, dir * 3f, 0.8f, 0.1f, Color.white);
        for (int i = 0; i < 6; i++)
            Emit(_spark, pos, Cone(dir, 22f) * Random.Range(7f, 13f), Random.Range(0.1f, 0.16f), Random.Range(0.1f, 0.18f), color);
        Emit(_smoke, pos + dir * 0.3f, dir * 1.2f + Vector3.up * 0.3f, 0.45f, 0.4f, new Color(0.8f, 0.8f, 0.85f, 0.4f));
        h.Flash(pos, color, 4f, 7f, 0.09f);
    }

    public static void Impact(Vector3 pos, Vector3 normal, Color color)
    {
        var h = Host;
        Emit(_flash, pos + normal * 0.08f, Vector3.zero, 1.3f, 0.1f, color);
        Emit(_flash, pos + normal * 0.08f, Vector3.zero, 0.6f, 0.08f, Color.white);
        Emit(_ring, pos + normal * 0.05f, Vector3.zero, 1.4f, 0.2f, color);
        for (int i = 0; i < 10; i++)
            Emit(_spark, pos, Cone(normal, 60f) * Random.Range(4f, 10f), Random.Range(0.09f, 0.15f), Random.Range(0.18f, 0.4f), color);
        for (int i = 0; i < 4; i++)
            Emit(_dust, pos + normal * 0.15f, Cone(normal, 50f) * Random.Range(0.8f, 2f), Random.Range(0.8f, 1.2f), Random.Range(0.5f, 0.9f), new Color(0.7f, 0.6f, 0.5f, 0.7f));
        h.Flash(pos + normal * 0.3f, color, 2.5f, 4.5f, 0.08f);
    }

    public static void HitSparks(Vector3 pos, Vector3 dir, Color color)
    {
        var h = Host;
        Emit(_flash, pos, Vector3.zero, 1.8f, 0.11f, Color.white);
        Emit(_flash, pos, Vector3.zero, 2.4f, 0.14f, color);
        for (int i = 0; i < 14; i++)
            Emit(_spark, pos, Cone(-dir + Vector3.up * 0.3f, 70f) * Random.Range(5f, 11f), Random.Range(0.1f, 0.18f), Random.Range(0.25f, 0.45f), color);
        Emit(_ring, pos, Vector3.zero, 2f, 0.22f, color);
        h.Flash(pos, color, 3f, 6f, 0.1f);
    }

    public static void Explosion(Vector3 pos, float scale, Color color)
    {
        var h = Host;
        Emit(_flash, pos, Vector3.zero, 4f * scale, 0.12f, Color.white);
        for (int i = 0; i < 14; i++)
            Emit(_glow, pos + Random.insideUnitSphere * 0.4f * scale, Random.insideUnitSphere * 4f * scale + Vector3.up * 1.5f,
                 Random.Range(1.0f, 1.8f) * scale, Random.Range(0.35f, 0.6f), Color.Lerp(color, new Color(1f, 0.85f, 0.3f), Random.value * 0.6f));
        for (int i = 0; i < 24; i++)
            Emit(_spark, pos, Random.onUnitSphere * Random.Range(7f, 16f) * scale + Vector3.up * 3f, Random.Range(0.08f, 0.16f), Random.Range(0.4f, 0.9f), new Color(1f, 0.7f, 0.25f));
        for (int i = 0; i < 10; i++)
            Emit(_smoke, pos + Random.insideUnitSphere * 0.6f * scale, Random.insideUnitSphere * 1.8f + Vector3.up * 1.8f,
                 Random.Range(1.4f, 2.4f) * scale, Random.Range(1.0f, 1.8f), new Color(0.22f, 0.22f, 0.25f, 0.7f));
        Emit(_ring, pos + Vector3.down * 0.5f, Vector3.zero, 7f * scale, 0.35f, color);
        h.Flash(pos, new Color(1f, 0.6f, 0.25f), 8f, 14f * scale, 0.25f);
    }

    public static void PickupBurst(Vector3 pos, Color color)
    {
        var h = Host;
        Emit(_flash, pos, Vector3.zero, 3f, 0.15f, color);
        for (int i = 0; i < 26; i++)
            Emit(_star, pos, Random.onUnitSphere * Random.Range(2f, 6f) + Vector3.up * 2.5f, Random.Range(0.25f, 0.5f), Random.Range(0.5f, 0.9f), Color.Lerp(color, Color.white, Random.value * 0.5f));
        Emit(_ring, pos + Vector3.down * 0.6f, Vector3.zero, 5f, 0.4f, color);
        Emit(_ring, pos + Vector3.down * 0.6f, Vector3.zero, 3f, 0.3f, Color.white);
        h.Flash(pos, color, 5f, 8f, 0.3f);
    }

    public static void Sparkle(Vector3 pos, float radius, Color color)
    {
        Emit(_star, pos + Random.insideUnitSphere * radius, Vector3.up * Random.Range(0.3f, 0.9f), Random.Range(0.12f, 0.25f), Random.Range(0.6f, 1.1f), color);
    }

    public static void Dust(Vector3 pos, float amount)
    {
        Host.GetHashCode();
        int n = Mathf.Clamp(Mathf.RoundToInt(3 * amount), 1, 10);
        for (int i = 0; i < n; i++)
        {
            Vector3 v = new Vector3(Random.Range(-1f, 1f), 0.25f, Random.Range(-1f, 1f)).normalized * Random.Range(0.8f, 2.2f) * Mathf.Sqrt(amount);
            Emit(_dust, pos + new Vector3(v.x, 0f, v.z) * 0.1f, v, Random.Range(0.5f, 0.9f) * Mathf.Lerp(0.8f, 1.3f, amount * 0.3f), Random.Range(0.4f, 0.7f), new Color(0.7f, 0.6f, 0.48f, 0.5f));
        }
    }

    /// <summary>A short glowing puff - used for the turret orb's tail and its charge-up.</summary>
    public static void Trail(Vector3 pos, Color color, float size)
    {
        Host.GetHashCode();
        Emit(_glow, pos + Random.insideUnitSphere * 0.05f, Random.insideUnitSphere * 0.3f, size, 0.28f, color);
    }

    public static void Ring(Vector3 pos, float size, float life, Color color)
    {
        Host.GetHashCode();
        Emit(_ring, pos, Vector3.zero, size, life, color);
    }

    public static void Light(Vector3 pos, Color c, float intensity, float range, float duration)
    {
        Host.Flash(pos, c, intensity, range, duration);
    }

    public static void Debris(Vector3 pos, Material[] mats, int count, float force, Collider[] ignore)
    {
        Host.SpawnDebris(pos, mats, count, force, ignore);
    }
}
