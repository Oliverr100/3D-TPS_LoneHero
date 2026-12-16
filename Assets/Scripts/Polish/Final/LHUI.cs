using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// FINAL UI (Lone Hero): helpers that build UI from code in the same chunky style as the new UI
/// (Lilita One, dark slate rounded panels, gold / green accents, 1920x1080 reference).
/// </summary>
public static class LHUI
{
    public static readonly Color Panel = new Color(0.063f, 0.078f, 0.118f, 0.78f);
    public static readonly Color PanelSolid = new Color(0.063f, 0.078f, 0.118f, 0.94f);
    public static readonly Color Slate = new Color(0.063f, 0.078f, 0.118f, 0.88f);
    public static readonly Color Green = new Color(0.49f, 0.94f, 0.42f);
    public static readonly Color Red = new Color(1f, 0.33f, 0.33f);
    public static readonly Color Gold = new Color(1f, 0.82f, 0.36f);
    public static readonly Color GoldDark = new Color(0.72f, 0.54f, 0.16f);
    public static readonly Color Dim = new Color(1f, 1f, 1f, 0.6f);
    public static readonly Color Ink = new Color(0.07f, 0.06f, 0.04f, 1f);
    public static readonly Color Track = new Color(0.23f, 0.25f, 0.3f, 1f);
    public static readonly Color DroneRed = new Color(1f, 0.45f, 0.35f);

    public enum Style { Outline, Thin, Plain }
    public enum ButtonStyle { Gold, Slate, Glass }

    private static LHFinalKit K => LHFinal.Kit;

    public static Canvas Canvas(string name, int order, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.layer = LayerMask.NameToLayer("UI");
        if (parent != null) go.transform.SetParent(parent, false);
        var c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = order;
        var cs = go.GetComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920f, 1080f);
        cs.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        cs.matchWidthOrHeight = 0.5f;
        return c;
    }

    public static RectTransform Node(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    public static RectTransform At(RectTransform rt, Vector2 pos, Vector2 size) => Place(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
    public static RectTransform TopLeft(RectTransform rt, Vector2 pos, Vector2 size) => Place(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size);
    public static RectTransform TopRight(RectTransform rt, Vector2 pos, Vector2 size) => Place(rt, new Vector2(1f, 1f), new Vector2(1f, 1f), pos, size);
    public static RectTransform TopMid(RectTransform rt, Vector2 pos, Vector2 size) => Place(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), pos, size);
    public static RectTransform LeftMid(RectTransform rt, Vector2 pos, Vector2 size) => Place(rt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), pos, size);

    public static RectTransform Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt;
    }

    /// <summary>Rounded panel (the new UI's ui_round sprite).</summary>
    public static Image Panel9(RectTransform rt, Color c, bool raycast = false, float ppu = 1.4f)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = K.round;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = ppu;
        img.color = c;
        img.raycastTarget = raycast;
        return img;
    }

    public static Image Img(RectTransform rt, Sprite s, Color c, bool raycast = false)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = s;
        img.color = c;
        img.preserveAspect = true;
        img.raycastTarget = raycast;
        return img;
    }

    public static Image Solid(RectTransform rt, Color c, bool raycast = false)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = K.white;
        img.color = c;
        img.raycastTarget = raycast;
        return img;
    }

    public static TextMeshProUGUI Text(RectTransform rt, string text, float size, Color color,
                                       TextAlignmentOptions align = TextAlignmentOptions.Center, Style style = Style.Outline)
    {
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.font = K.font;
        if (style == Style.Outline && K.outline != null) t.fontSharedMaterial = K.outline;
        else if (style == Style.Thin && K.thin != null) t.fontSharedMaterial = K.thin;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.enableWordWrapping = false;
        t.overflowMode = TextOverflowModes.Overflow;
        t.richText = true;
        t.raycastTarget = false;
        return t;
    }

    public static Button Button(Transform parent, string label, Vector2 size, float fontSize, ButtonStyle style, Action onClick,
                                TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        var rt = Node(label + " Button", parent);
        rt.sizeDelta = size;
        Color bg = style == ButtonStyle.Gold ? Gold : (style == ButtonStyle.Slate ? Slate : new Color(1f, 1f, 1f, 0.1f));
        var img = Panel9(rt, bg, true);
        if (style != ButtonStyle.Glass)
        {
            var sh = rt.gameObject.AddComponent<Shadow>();
            sh.effectColor = style == ButtonStyle.Gold ? GoldDark : new Color(0f, 0f, 0f, 0.35f);
            sh.effectDistance = new Vector2(0f, -7f);
        }
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        var colors = b.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = Color.white;
        colors.selectedColor = Color.white;
        colors.pressedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
        colors.fadeDuration = 0.06f;
        b.colors = colors;
        var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
        rt.gameObject.AddComponent<LHUiButton>();
        var lb = Stretch(Node("Label", rt));
        lb.offsetMin = new Vector2(align == TextAlignmentOptions.Left ? 34f : 10f, 4f);
        lb.offsetMax = new Vector2(-10f, 0f);
        Text(lb, label, fontSize, style == ButtonStyle.Gold ? Ink : Color.white, align, style == ButtonStyle.Gold ? Style.Plain : Style.Thin);
        if (onClick != null) b.onClick.AddListener(() => { LHAudio.Play("ui_click", 1f, 0f); onClick(); });
        return b;
    }

    public static RectTransform Key(Transform parent, string key, float height, float fontSize)
    {
        var rt = Node("Key " + key, parent);
        var t = Text(Stretch(Node("Text", rt)), key, fontSize, Color.white, TextAlignmentOptions.Center, Style.Plain);
        t.rectTransform.offsetMin = new Vector2(0f, 3f);
        float w = Mathf.Max(height, t.GetPreferredValues(key).x + 26f);
        rt.sizeDelta = new Vector2(w, height);
        Panel9(rt, new Color(0.063f, 0.078f, 0.118f, 0.92f), false, 2.2f);
        var ol = Stretch(Node("Edge", rt));
        var oi = ol.gameObject.AddComponent<Image>();
        oi.sprite = K.roundOutline;
        oi.type = Image.Type.Sliced;
        oi.pixelsPerUnitMultiplier = 2.2f;
        oi.color = new Color(1f, 1f, 1f, 0.28f);
        oi.raycastTarget = false;
        ol.SetAsFirstSibling();
        var le = rt.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = w;
        le.preferredHeight = height;
        return rt;
    }

    public static RectTransform KeyRow(Transform parent, Vector2 pos, float fontSize, params string[] items)
    {
        var row = At(Node("Key Row", parent), pos, new Vector2(1880f, fontSize * 2f));
        var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.childAlignment = TextAnchor.MiddleCenter;
        h.spacing = 8f;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        foreach (var it in items)
        {
            if (it == "|")
            {
                var gap = Node("Gap", row).gameObject.AddComponent<LayoutElement>();
                gap.preferredWidth = 26f;
            }
            else if (it.StartsWith("#")) Key(row, it.Substring(1), fontSize * 1.75f, fontSize);
            else
            {
                var l = Node("Label " + it, row);
                var t = Text(l, it, fontSize * 1.08f, Color.white, TextAlignmentOptions.Center, Style.Outline);
                var le = l.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = t.GetPreferredValues(it).x + 6f;
                le.preferredHeight = fontSize * 1.5f;
            }
        }
        return row;
    }

    // ------------------------------------------------------------------ generated sprites

    private static Sprite gradient, ring, disk;

    /// <summary>White, fully opaque on the left, fading to clear on the right.</summary>
    public static Sprite Gradient
    {
        get
        {
            if (gradient != null) return gradient;
            var tex = new Texture2D(256, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 256; x++)
            {
                float a = 1f - Mathf.SmoothStep(0f, 1f, x / 255f);
                for (int y = 0; y < 4; y++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            gradient = Sprite.Create(tex, new Rect(0, 0, 256, 4), new Vector2(0.5f, 0.5f), 100f);
            return gradient;
        }
    }

    public static Sprite Ring
    {
        get
        {
            if (ring != null) return ring;
            ring = Circle(256, 0.83f, 1f);
            return ring;
        }
    }

    public static Sprite Disk
    {
        get
        {
            if (disk != null) return disk;
            disk = Circle(96, 0f, 1f);
            return disk;
        }
    }

    private static Sprite Circle(int size, float inner, float outer)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r)) / r;
                float a = Mathf.Clamp01((outer - d) * r) * Mathf.Clamp01((d - inner) * r + (inner <= 0f ? 1f : 0f));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    // ------------------------------------------------------------------ easing

    public static float BackOut(float x)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        x = Mathf.Clamp01(x) - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }

    public static float EaseOut(float x)
    {
        x = Mathf.Clamp01(x);
        return 1f - (1f - x) * (1f - x) * (1f - x);
    }

    public static CanvasGroup Group(Component c)
    {
        var g = c.GetComponent<CanvasGroup>();
        if (g == null) g = c.gameObject.AddComponent<CanvasGroup>();
        return g;
    }

    public static string Clock(float s)
    {
        if (s < 0f) return "--:--";
        int m = Mathf.FloorToInt(s / 60f);
        int sec = Mathf.FloorToInt(s % 60f);
        return m.ToString("00") + ":" + sec.ToString("00");
    }
}
