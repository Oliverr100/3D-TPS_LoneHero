using UnityEngine;

/// <summary>
/// POLISH: makes a power cell easy to spot: it spins, bobs up and down, glows, gives off
/// sparkles, and has a tall light beam so you can find it from far away.
/// </summary>
public class LHItemVisual : MonoBehaviour
{
    public float SpinSpeed = 90f;
    public float BobHeight = 0.25f;
    public float BobSpeed = 2.2f;
    public Color Glow = new Color(0.45f, 1f, 0.4f);
    public Light GlowLight;
    public Transform Beam;
    public float SparklesPerSecond = 6f;

    private Vector3 _basePos;
    private float _phase;
    private float _lightBase;
    private float _sparkle;

    void Start()
    {
        _basePos = transform.position;
        _phase = Random.value * 10f;
        if (GlowLight != null) _lightBase = GlowLight.intensity;
        var anim = GetComponent<Animator>();
        if (anim != null) anim.enabled = false; // the code below does the animation now
    }

    void Update()
    {
        float t = Time.time + _phase;
        transform.position = _basePos + Vector3.up * (Mathf.Sin(t * BobSpeed) * BobHeight);
        transform.rotation = Quaternion.Euler(0f, t * SpinSpeed, 0f);
        if (Beam != null) Beam.position = new Vector3(_basePos.x, _basePos.y - 0.6f, _basePos.z);
        if (GlowLight != null) GlowLight.intensity = _lightBase * (0.8f + 0.2f * Mathf.Sin(t * 4f));

        _sparkle += SparklesPerSecond * Time.deltaTime;
        while (_sparkle >= 1f)
        {
            _sparkle -= 1f;
            LHFx.Sparkle(transform.position, 0.9f, Glow);
        }
    }
}
