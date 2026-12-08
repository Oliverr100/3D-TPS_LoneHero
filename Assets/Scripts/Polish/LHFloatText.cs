using TMPro;
using UnityEngine;

/// <summary>
/// POLISH: a short text that pops up in the world (like "+1 POWER CELL" or "!"),
/// always faces the camera, floats up and fades out.
/// </summary>
public class LHFloatText : MonoBehaviour
{
    public float Life = 1f;
    public float Rise = 1.4f;
    public bool Follow;
    public Transform FollowTarget;
    public Vector3 FollowOffset;

    private TextMeshPro _tmp;
    private float _t;
    private Vector3 _start;
    private float _baseSize;
    private Color _color;

    private static TMP_FontAsset _font;
    private static Material _fontMat;

    public static TMP_FontAsset Font
    {
        get
        {
            if (_font == null) _font = Resources.Load<TMP_FontAsset>("LHFont");
            if (_font == null) _font = TMP_Settings.defaultFontAsset;
            return _font;
        }
    }

    public static Material FontOutlineMaterial
    {
        get
        {
            if (_fontMat == null) _fontMat = Resources.Load<Material>("LHFontOutline");
            return _fontMat;
        }
    }

    public static LHFloatText Spawn(Vector3 pos, string text, Color color, float size = 1f, float life = 1.1f)
    {
        var go = new GameObject("Float text");
        go.transform.position = pos;
        var ft = go.AddComponent<LHFloatText>();
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.font = Font;
        if (FontOutlineMaterial != null) tmp.fontSharedMaterial = FontOutlineMaterial;
        tmp.text = text;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableWordWrapping = false;
        tmp.fontSize = 6f * size;
        tmp.color = color;
        tmp.rectTransform.sizeDelta = new Vector2(20f, 4f);
        ft._tmp = tmp;
        ft._baseSize = tmp.fontSize;
        ft._color = color;
        ft.Life = life;
        ft._start = pos;
        return ft;
    }

    void LateUpdate()
    {
        _t += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(_t / Life);
        Vector3 basePos = Follow && FollowTarget != null ? FollowTarget.position + FollowOffset : _start;
        transform.position = basePos + Vector3.up * Rise * (1f - (1f - k) * (1f - k));
        Camera cam = Camera.main;
        if (cam != null) transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
        // pop in, then shrink a little while fading
        float pop = k < 0.12f ? Mathf.Lerp(0.3f, 1.2f, k / 0.12f) : Mathf.Lerp(1.2f, 1f, Mathf.Clamp01((k - 0.12f) / 0.15f));
        if (_tmp != null)
        {
            _tmp.fontSize = _baseSize * pop;
            Color c = _color;
            c.a = k < 0.7f ? 1f : 1f - (k - 0.7f) / 0.3f;
            _tmp.color = c;
        }
        if (_t >= Life) Destroy(gameObject);
    }
}
