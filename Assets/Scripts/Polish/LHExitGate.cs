using System.Collections;
using UnityEngine;

/// <summary>
/// POLISH: the exit. It stays locked (red lights) until every power cell is collected, then
/// the bars slide up, the lights turn green, and walking through it wins the game.
/// Needs a trigger collider on this object for the "walk through" check.
/// </summary>
public class LHExitGate : MonoBehaviour
{
    public Transform Bars;
    public float OpenHeight = 3.6f;
    public float OpenTime = 1.6f;
    public Light[] Lamps;
    public Renderer[] LampRenderers;
    public Transform Beam;
    public Color LockedColor = new Color(1f, 0.25f, 0.2f);
    public Color OpenColor = new Color(0.4f, 1f, 0.45f);

    public bool IsOpen { get; private set; }

    private float _nextLockedMessage;
    private MaterialPropertyBlock _mpb;
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    void Start()
    {
        _mpb = new MaterialPropertyBlock();
        SetColor(LockedColor);
        if (Beam != null) Beam.gameObject.SetActive(false);
    }

    private void SetColor(Color c)
    {
        if (Lamps != null) foreach (var l in Lamps) if (l != null) l.color = c;
        if (LampRenderers != null)
            foreach (var r in LampRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, c);
                _mpb.SetColor(EmissionId, c * 3f);
                r.SetPropertyBlock(_mpb);
            }
    }

    public void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        StartCoroutine(OpenRoutine());
    }

    private IEnumerator OpenRoutine()
    {
        LHAudio.PlayAt("gate_open", transform.position + Vector3.up * 2f, 1f, 0f, 120f);
        LHAudio.Play("gate_open", 0.45f, 0f);
        CameraBehavior.Shake(0.25f);
        Vector3 start = Bars != null ? Bars.localPosition : Vector3.zero;
        float t = 0f;
        while (t < OpenTime)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, t / OpenTime);
            if (Bars != null) Bars.localPosition = start + Vector3.up * OpenHeight * k;
            SetColor(Color.Lerp(LockedColor, OpenColor, k));
            yield return null;
        }
        SetColor(OpenColor);
        if (Beam != null) Beam.gameObject.SetActive(true);
        LHFx.PickupBurst(transform.position + Vector3.up * 2f, OpenColor);
    }

    void OnTriggerEnter(Collider other)
    {
        if (!IsPlayer(other)) return;
        GameBehavior gm = GameBehavior.Instance;
        if (gm == null) return;
        if (IsOpen) gm.ReachedExit();
        else if (Time.time >= _nextLockedMessage)
        {
            _nextLockedMessage = Time.time + 3f;
            gm.ShowMessage("The gate is locked. Find all " + gm.MaxItems + " power cells first! (" + gm.Items + "/" + gm.MaxItems + ")");
            LHAudio.Play("enemy_alert", 0.5f, 0f, 0.7f);
        }
    }

    private static bool IsPlayer(Collider c)
    {
        return c.name == "Player" || (c.attachedRigidbody != null && c.attachedRigidbody.name == "Player");
    }
}
