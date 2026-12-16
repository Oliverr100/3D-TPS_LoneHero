using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// POLISH: soft cloud shadows drifting over the map (a scrolling cookie on the sun light).
/// Turns itself off again when disabled (e.g. Use Old Look).
/// </summary>
public class LHCloudShadows : MonoBehaviour
{
    public Texture2D Cookie;
    public float Size = 170f;
    public Vector2 Speed = new Vector2(2.2f, 1.1f);

    private Light _sun;
    private UniversalAdditionalLightData _data;
    private Vector2 _offset;

    void OnEnable()
    {
        _sun = RenderSettings.sun;
        if (_sun == null)
            foreach (var l in FindObjectsOfType<Light>()) if (l.type == LightType.Directional) { _sun = l; break; }
        if (_sun == null || Cookie == null) return;
        _sun.cookie = Cookie;
        _data = _sun.GetComponent<UniversalAdditionalLightData>();
        if (_data != null) _data.lightCookieSize = new Vector2(Size, Size);
    }

    void OnDisable()
    {
        if (_sun != null && _sun.cookie == Cookie) _sun.cookie = null;
    }

    void Update()
    {
        if (_data == null) return;
        _offset += Speed * Time.deltaTime;
        _data.lightCookieOffset = _offset;
    }
}
