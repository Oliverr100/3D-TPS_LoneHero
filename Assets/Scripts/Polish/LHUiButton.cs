using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>POLISH: buttons grow a little and tick when hovered, squish when pressed.</summary>
public class LHUiButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    public float HoverScale = 1.06f;
    public float PressScale = 0.95f;
    private float _target = 1f;
    private bool _hover;

    public void OnPointerEnter(PointerEventData e) { _hover = true; _target = HoverScale; LHAudio.Play("ui_hover", 0.8f, 0f); }
    public void OnPointerExit(PointerEventData e) { _hover = false; _target = 1f; }
    public void OnPointerDown(PointerEventData e) { _target = PressScale; }
    public void OnPointerUp(PointerEventData e) { _target = _hover ? HoverScale : 1f; }

    void Update()
    {
        float s = Mathf.Lerp(transform.localScale.x, _target, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
        transform.localScale = Vector3.one * s;
    }
}
