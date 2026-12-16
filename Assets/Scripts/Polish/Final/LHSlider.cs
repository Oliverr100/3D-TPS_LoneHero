using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>FINAL UI (Lone Hero): a rounded slider (dark track, gold fill, white knob). Click or drag.</summary>
public class LHSlider : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    public RectTransform area;
    public RectTransform fill;
    public RectTransform knob;
    public TextMeshProUGUI valueText;
    public Func<float, string> format;
    public Action<float> onChanged;
    public Action onReleased;

    public float Value { get; private set; }

    public void Set(float v, bool notify)
    {
        Value = Mathf.Clamp01(v);
        if (fill != null) fill.anchorMax = new Vector2(Value, 1f);
        if (knob != null) knob.anchorMin = knob.anchorMax = new Vector2(Value, 0.5f);
        if (valueText != null) valueText.text = format != null ? format(Value) : Mathf.RoundToInt(Value * 100f) + "%";
        if (notify) onChanged?.Invoke(Value);
    }

    private void FromPointer(PointerEventData e)
    {
        if (area == null) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out Vector2 local)) return;
        Rect r = area.rect;
        float v = Mathf.InverseLerp(r.xMin, r.xMax, local.x);
        v = Mathf.Round(v * 20f) / 20f;
        if (!Mathf.Approximately(v, Value)) Set(v, true);
    }

    public void OnPointerDown(PointerEventData e) { FromPointer(e); }
    public void OnDrag(PointerEventData e) { FromPointer(e); }
    public void OnPointerUp(PointerEventData e) { onReleased?.Invoke(); }
}
