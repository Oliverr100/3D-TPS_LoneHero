using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// POLISH: runs the short-lived parts of LHFx effects: flash lights that fade out and
/// flying debris chunks that shrink away. Created automatically, you never add this yourself.
/// </summary>
public class LHFxHost : MonoBehaviour
{
    private class FlashLight { public Light light; public float time, duration, intensity; }
    private class Chunk { public Transform t; public Vector3 scale; public float time, life; }

    private readonly List<FlashLight> _lights = new List<FlashLight>();
    private readonly List<Chunk> _chunks = new List<Chunk>();

    public void Flash(Vector3 pos, Color color, float intensity, float range, float duration)
    {
        FlashLight f = null;
        foreach (var l in _lights) if (l.time >= l.duration) { f = l; break; }
        if (f == null)
        {
            if (_lights.Count >= 6) f = _lights[0];
            else
            {
                var go = new GameObject("FX light");
                go.transform.SetParent(transform, false);
                var li = go.AddComponent<Light>();
                li.type = LightType.Point;
                li.shadows = LightShadows.None;
                f = new FlashLight { light = li };
                _lights.Add(f);
            }
        }
        f.light.transform.position = pos;
        f.light.color = color;
        f.light.range = range;
        f.light.intensity = intensity;
        f.light.enabled = true;
        f.intensity = intensity;
        f.duration = Mathf.Max(0.01f, duration);
        f.time = 0f;
    }

    public void SpawnDebris(Vector3 pos, Material[] mats, int count, float force, Collider[] ignore)
    {
        for (int i = 0; i < count; i++)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            c.name = "Debris";
            c.layer = 2; // Ignore Raycast, so the camera and bullets ignore it
            float s = Random.Range(0.15f, 0.38f);
            c.transform.position = pos + Random.insideUnitSphere * 0.5f;
            c.transform.rotation = Random.rotation;
            c.transform.localScale = Vector3.one * s;
            var r = c.GetComponent<Renderer>();
            if (mats != null && mats.Length > 0 && mats[i % mats.Length] != null) r.sharedMaterial = mats[i % mats.Length];
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var col = c.GetComponent<Collider>();
            if (ignore != null) foreach (var ig in ignore) if (ig != null) Physics.IgnoreCollision(col, ig);
            var rb = c.AddComponent<Rigidbody>();
            rb.mass = 0.2f;
            rb.velocity = (Random.onUnitSphere + Vector3.up * 1.2f).normalized * force * Random.Range(0.6f, 1.2f);
            rb.angularVelocity = Random.insideUnitSphere * 15f;
            _chunks.Add(new Chunk { t = c.transform, scale = c.transform.localScale, life = Random.Range(1.4f, 2.2f) });
        }
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        foreach (var f in _lights)
        {
            if (f.time >= f.duration) continue;
            f.time += dt;
            float k = 1f - Mathf.Clamp01(f.time / f.duration);
            f.light.intensity = f.intensity * k * k;
            if (f.time >= f.duration) f.light.enabled = false;
        }
        for (int i = _chunks.Count - 1; i >= 0; i--)
        {
            var c = _chunks[i];
            if (c.t == null) { _chunks.RemoveAt(i); continue; }
            c.time += Time.deltaTime;
            float shrink = Mathf.Clamp01((c.life - c.time) / 0.5f);
            c.t.localScale = c.scale * shrink;
            if (c.time >= c.life) { Destroy(c.t.gameObject); _chunks.RemoveAt(i); }
        }
    }
}
