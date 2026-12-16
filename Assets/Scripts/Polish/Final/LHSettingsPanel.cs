using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// FINAL UI (Lone Hero): the SETTINGS card (main menu and pause menu). MUSIC, SOUND, MOUSE SENSITIVITY,
/// INVERT MOUSE Y, SCREEN SHAKE, OBJECTIVE MARKERS and GRAPHICS (the game's own HIGH / LOW switch).
/// </summary>
public class LHSettingsPanel : MonoBehaviour
{
    public Action Closed;
    public bool IsOpen => gameObject.activeSelf;

    private RectTransform card;
    private readonly List<Action> refreshers = new List<Action>();
    private Coroutine anim;

    public static LHSettingsPanel Create(Transform parent, Vector2 pos)
    {
        var card = LHUI.At(LHUI.Node("Settings Card", parent), pos, new Vector2(960f, 864f));
        LHUI.Panel9(card, LHUI.PanelSolid, true);
        var p = card.gameObject.AddComponent<LHSettingsPanel>();
        p.card = card;
        p.Build();
        card.gameObject.SetActive(false);
        return p;
    }

    private void Build()
    {
        LHUI.Text(LHUI.TopLeft(LHUI.Node("Title", card), new Vector2(50f, -30f), new Vector2(600f, 90f)), "SETTINGS", 66f, LHUI.Gold, TextAlignmentOptions.Left);

        int i = 0;
        SliderRow(i++, "MUSIC", () => LHSettings.Music, v => LHSettings.Music = v, null, null);
        SliderRow(i++, "SOUND", () => LHSettings.Sfx, v => LHSettings.Sfx = v, () => LHAudio.Play("pickup", 0.8f, 0f), null);
        SliderRow(i++, "MOUSE SENSITIVITY", () => LHSettings.Sensitivity, v => LHSettings.Sensitivity = v, null,
                  v => { float m = v <= 0.5f ? Mathf.Lerp(0.3f, 1f, v / 0.5f) : Mathf.Lerp(1f, 2f, (v - 0.5f) / 0.5f); return m.ToString("0.0") + "x"; });
        SwitchRow(i++, "INVERT MOUSE Y", () => LHSettings.InvertY, v => LHSettings.InvertY = v);
        SwitchRow(i++, "SCREEN SHAKE", () => LHSettings.Shake, v => LHSettings.Shake = v);
        SwitchRow(i++, "OBJECTIVE MARKERS", () => LHSettings.Markers, v => LHSettings.Markers = v);
        GraphicsRow(i++);

        var back = LHUI.Button(card, "BACK", new Vector2(336f, 96f), 46f, LHUI.ButtonStyle.Glass, Close);
        LHUI.TopMid((RectTransform)back.transform, new Vector2(0f, -786f), new Vector2(336f, 96f));
    }

    private RectTransform Row(int i, string label)
    {
        float y = -150f - i * 86f;
        var row = LHUI.TopLeft(LHUI.Node("Row " + label, card), new Vector2(0f, y), new Vector2(960f, 64f));
        LHUI.Text(LHUI.LeftMid(LHUI.Node("Label", row), new Vector2(52f, 2f), new Vector2(430f, 56f)), label, 38f, Color.white, TextAlignmentOptions.Left, LHUI.Style.Thin);
        if (i < 6)
        {
            var line = LHUI.Place(LHUI.Node("Line", row), new Vector2(0f, 0f), new Vector2(0f, 0.5f), new Vector2(52f, -11f), new Vector2(860f, 2f));
            LHUI.Solid(line, new Color(1f, 1f, 1f, 0.06f));
        }
        return row;
    }

    private void SliderRow(int i, string label, Func<float> get, Action<float> set, Action released, Func<float, string> format)
    {
        var row = Row(i, label);
        var track = LHUI.LeftMid(LHUI.Node("Track", row), new Vector2(496f, 0f), new Vector2(296f, 44f));
        var hit = track.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        hit.raycastTarget = true;
        var bar = LHUI.Stretch(LHUI.Node("Bar", track));
        bar.offsetMin = new Vector2(0f, 13f);
        bar.offsetMax = new Vector2(0f, -13f);
        LHUI.Panel9(bar, LHUI.Track, false, 2.8f);
        var area = LHUI.Stretch(LHUI.Node("Area", track));
        area.offsetMin = new Vector2(0f, 13f);
        area.offsetMax = new Vector2(0f, -13f);
        var fill = LHUI.Node("Fill", area);
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = new Vector2(get(), 1f);
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        LHUI.Panel9(fill, LHUI.Gold, false, 2.8f);
        var knob = LHUI.Node("Knob", area);
        knob.sizeDelta = new Vector2(42f, 42f);
        knob.anchoredPosition = Vector2.zero;
        var ring = LHUI.Img(knob, LHUI.Disk, LHUI.Gold);
        ring.preserveAspect = false;
        var inner = LHUI.Img(LHUI.At(LHUI.Node("Inner", knob), Vector2.zero, new Vector2(28f, 28f)), LHUI.Disk, Color.white);
        inner.preserveAspect = false;
        var val = LHUI.Text(LHUI.LeftMid(LHUI.Node("Value", row), new Vector2(832f, 2f), new Vector2(92f, 50f)), "100%", 36f, Color.white, TextAlignmentOptions.Right, LHUI.Style.Thin);

        var s = track.gameObject.AddComponent<LHSlider>();
        s.area = area;
        s.fill = fill;
        s.knob = knob;
        s.valueText = val;
        s.format = format;
        s.onChanged = v => set(v);
        s.onReleased = released;
        s.Set(get(), false);
        refreshers.Add(() => s.Set(get(), false));
    }

    private void SwitchRow(int i, string label, Func<bool> get, Action<bool> set)
    {
        var row = Row(i, label);
        var pill = LHUI.LeftMid(LHUI.Node("Switch", row), new Vector2(712f, 0f), new Vector2(104f, 50f));
        var bg = LHUI.Panel9(pill, LHUI.Track, true, 0.88f);
        var knob = LHUI.Img(LHUI.Place(LHUI.Node("Knob", pill), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(26f, 0f), new Vector2(38f, 38f)), LHUI.Disk, Color.white);
        knob.preserveAspect = false;
        var txt = LHUI.Text(LHUI.LeftMid(LHUI.Node("Value", row), new Vector2(828f, 2f), new Vector2(90f, 50f)), "ON", 36f, Color.white, TextAlignmentOptions.Right, LHUI.Style.Thin);
        var b = pill.gameObject.AddComponent<Button>();
        b.targetGraphic = bg;
        var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
        b.onClick.AddListener(() => { LHAudio.Play("ui_click", 1f, 0f); set(!get()); RefreshAll(); });
        refreshers.Add(() =>
        {
            bool v = get();
            bg.color = v ? LHUI.Green : LHUI.Track;
            knob.rectTransform.anchoredPosition = new Vector2(v ? 78f : 26f, 0f);
            txt.text = v ? "ON" : "OFF";
            txt.color = v ? Color.white : LHUI.Dim;
        });
    }

    private void GraphicsRow(int i)
    {
        var row = Row(i, "GRAPHICS");
        var box = LHUI.LeftMid(LHUI.Node("Segments", row), new Vector2(592f, 0f), new Vector2(326f, 56f));
        LHUI.Panel9(box, LHUI.Track, false, 1.8f);
        Image hi = null, lo = null;
        TextMeshProUGUI hiT = null, loT = null;

        void Option(string text, float x, bool high)
        {
            var rt = LHUI.LeftMid(LHUI.Node(text, box), new Vector2(x, 0f), new Vector2(157f, 46f));
            var img = LHUI.Panel9(rt, LHUI.Gold, true, 2f);
            var t = LHUI.Text(LHUI.Stretch(LHUI.Node("Text", rt)), text, 32f, LHUI.Ink, TextAlignmentOptions.Center, LHUI.Style.Plain);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
            b.onClick.AddListener(() =>
            {
                LHAudio.Play("ui_click", 1f, 0f);
                if (LHGraphicsQuality.IsHigh != high) LHGraphicsQuality.Apply(high);
                RefreshAll();
            });
            if (high) { hi = img; hiT = t; } else { lo = img; loT = t; }
        }

        Option("HIGH", 5f, true);
        Option("LOW", 164f, false);
        refreshers.Add(() =>
        {
            bool h = LHGraphicsQuality.IsHigh;
            hi.color = h ? LHUI.Gold : new Color(0f, 0f, 0f, 0f);
            lo.color = h ? new Color(0f, 0f, 0f, 0f) : LHUI.Gold;
            hiT.color = h ? LHUI.Ink : LHUI.Dim;
            loT.color = h ? LHUI.Dim : LHUI.Ink;
        });
    }

    private void RefreshAll()
    {
        foreach (var r in refreshers) r();
    }

    public void Open()
    {
        gameObject.SetActive(true);
        RefreshAll();
        if (anim != null) StopCoroutine(anim);
        anim = StartCoroutine(Pop());
    }

    public void Close()
    {
        if (!IsOpen) return;
        LHSettings.Save();
        gameObject.SetActive(false);
        Closed?.Invoke();
    }

    private IEnumerator Pop()
    {
        float t = 0f;
        while (t < 0.28f)
        {
            t += Time.unscaledDeltaTime;
            card.localScale = Vector3.one * Mathf.LerpUnclamped(0.85f, 1f, LHUI.BackOut(t / 0.28f));
            yield return null;
        }
        card.localScale = Vector3.one;
    }
}
