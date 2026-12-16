using UnityEngine;

/// <summary>
/// POLISH: a little life in the air around the camera - glowing pollen floating in the sun
/// and a few leaves drifting down. Built in code, follows the camera.
/// </summary>
public class LHAmbientMotes : MonoBehaviour
{
    public Material PollenMaterial;
    public Material LeafMaterial;
    public float Radius = 22f;

    private ParticleSystem _pollen, _leaves;

    void Start()
    {
        _pollen = Make("Pollen", PollenMaterial, 26f, new Vector2(6f, 10f), new Vector2(0.06f, 0.14f), new Color(1f, 0.95f, 0.75f, 0.55f), 0.25f, false);
        _leaves = Make("Leaves", LeafMaterial, 2.5f, new Vector2(7f, 11f), new Vector2(0.18f, 0.3f), new Color(0.75f, 0.85f, 0.35f, 1f), 0.6f, true);
    }

    private ParticleSystem Make(string name, Material mat, float rate, Vector2 life, Vector2 size, Color color, float noise, bool falling)
    {
        if (mat == null) return null;
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startSpeed = 0f;
        main.maxParticles = 400;
        main.gravityModifier = falling ? 0.02f : -0.005f;
        if (falling)
        {
            var c2 = new Color(0.85f, 0.6f, 0.25f, 1f);
            main.startColor = new ParticleSystem.MinMaxGradient(color, c2);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        }
        else main.startColor = color;
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(Radius * 2f, falling ? 4f : 8f, Radius * 2f);
        shape.position = new Vector3(0f, falling ? 9f : 2.5f, 0f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0.25f, 0.7f);
        vel.y = falling ? new ParticleSystem.MinMaxCurve(-0.9f, -0.5f) : new ParticleSystem.MinMaxCurve(-0.05f, 0.12f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.3f);
        var nz = ps.noise;
        nz.enabled = true;
        nz.strength = noise;
        nz.frequency = 0.35f;
        nz.scrollSpeed = 0.25f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        if (falling)
        {
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-2.5f, 2.5f);
        }
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        ps.Play();
        return ps;
    }

    void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 p = cam.transform.position;
        // spawn box follows the camera (particles already in the air stay where they are)
        if (_pollen != null) _pollen.transform.position = p;
        if (_leaves != null) _leaves.transform.position = p;
    }
}
