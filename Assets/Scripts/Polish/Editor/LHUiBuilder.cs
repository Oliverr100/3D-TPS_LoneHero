using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static LHPolishUtil;

/// <summary>
/// POLISH (editor only): Tools > Polish > 3 - Build New UI, and Use Old UI / Use New UI.
/// Builds "LH HUD (new UI)" and switches the old "Canvas" off (it is kept, not deleted).
/// </summary>
public static class LHUiBuilder
{
    const string U = "Assets/Polish/UI/";
    const string HudName = "LH HUD (new UI)";
    static TMP_FontAsset _font;
    static Material _outline, _thin;
    static Sprite _round, _roundOutline, _white, _heart, _cellOn, _cellOff, _diamond, _arrow, _star, _drone, _clock, _vignette;

    static readonly Color Panel = new Color(0.063f, 0.078f, 0.118f, 0.78f);
    static readonly Color Green = new Color(0.49f, 0.94f, 0.42f);
    static readonly Color Gold = new Color(1f, 0.82f, 0.36f);
    static readonly Color Dim = new Color(1f, 1f, 1f, 0.6f);
    static readonly Color Ink = new Color(0.04f, 0.05f, 0.08f, 1f);

    [MenuItem("Tools/Polish/3 - Build New UI")]
    public static void Build()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.path.EndsWith("SampleScene3DOnly.unity"))
        {
            EditorUtility.DisplayDialog("Polish", "Open Assets/Scenes/SampleScene3DOnly first.", "OK");
            return;
        }
        LoadAssets();
        GameObject old = FindIncludingInactive(HudName);
        if (old != null) Object.DestroyImmediate(old);

        var gm = Object.FindObjectOfType<GameBehavior>(true);
        var player = Object.FindObjectOfType<MyPlayerBehaviour>(true);

        // canvas
        var cgo = new GameObject(HudName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = cgo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = cgo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        cgo.layer = LayerMask.NameToLayer("UI");
        Transform root = cgo.transform;
        var hud = cgo.AddComponent<LHHud>();
        hud.Game = gm;
        hud.Player = player;

        // damage vignette (under everything)
        var vig = Img(root, "Damage Vignette", _vignette, new Color(1, 0, 0, 0));
        Stretch(vig.rectTransform);
        vig.raycastTarget = false;
        hud.Vignette = vig;

        // markers container
        var markers = new GameObject("Markers", typeof(RectTransform)).GetComponent<RectTransform>();
        markers.SetParent(root, false);
        Stretch(markers);
        var mk = Img(markers, "Marker", _diamond, Green);
        mk.raycastTarget = false;
        Place(mk.rectTransform, new Vector2(0, 0), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 40));
        var mkLabel = Text(mk.transform, "Distance", "48 m", 24, Color.white, TextAlignmentOptions.Center, _thin);
        Place(mkLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -36), new Vector2(120, 30));
        hud.MarkerTemplate = mk.rectTransform;
        hud.DiamondSprite = _diamond;
        hud.ArrowSprite = _arrow;

        // ---------- status panel (top left)
        var status = Img(root, "Status Panel", _round, Panel, true);
        Place(status.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(34, -31), new Vector2(482, 186));
        hud.StatusPanel = status.rectTransform;
        var heart = Img(status.transform, "Heart", _heart, new Color(1f, 0.33f, 0.33f));
        Place(heart.rectTransform, new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(50, -46), new Vector2(46, 46));
        hud.HeartIcon = heart.rectTransform;
        var hl = Text(status.transform, "Health Label", "HEALTH", 31, Color.white, TextAlignmentOptions.Left, _outline);
        Place(hl.rectTransform, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(86, -46), new Vector2(200, 40));
        var hv = Text(status.transform, "Health Value", "10 / 10", 34, Color.white, TextAlignmentOptions.Right, _outline);
        Place(hv.rectTransform, new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-24, -46), new Vector2(180, 40));
        hud.HealthValue = hv;
        var segs = new List<Image>();
        for (int i = 0; i < 10; i++)
        {
            var s = Img(status.transform, "Segment " + (i + 1), _round, Green, true);
            s.pixelsPerUnitMultiplier = 3f;
            Place(s.rectTransform, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(28 + i * 43, -98), new Vector2(37, 24));
            segs.Add(s);
        }
        hud.HealthSegments = segs.ToArray();
        var cl = Text(status.transform, "Cells Label", "POWER CELLS", 29, Color.white, TextAlignmentOptions.Left, _outline);
        Place(cl.rectTransform, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(28, -150), new Vector2(260, 40));
        var cells = new List<Image>();
        for (int i = 0; i < 4; i++)
        {
            var c = Img(status.transform, "Cell " + (i + 1), _cellOff, Color.white);
            c.preserveAspect = true;
            Place(c.rectTransform, new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(318 + i * 46, -150), new Vector2(34, 48));
            cells.Add(c);
        }
        hud.CellIcons = cells.ToArray();
        hud.CellOn = _cellOn;
        hud.CellOff = _cellOff;

        // ---------- objective pill (top centre) + message line
        var pill = Img(root, "Objective", _round, Panel, true);
        Place(pill.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -29), new Vector2(760, 64));
        hud.ObjectivePill = pill.rectTransform;
        var dia = Img(pill.transform, "Icon", _diamond, Green);
        Place(dia.rectTransform, new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(40, 0), new Vector2(30, 30));
        var obj = Text(pill.transform, "Objective Text", "Find the power cells to unlock the gate  0/4", 30, Color.white, TextAlignmentOptions.Center, _thin);
        Place(obj.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(18, 0), new Vector2(680, 50));
        obj.richText = true;
        hud.Objective = obj;
        var msg = Text(root, "Message Line", "", 28, Color.white, TextAlignmentOptions.Center, _outline);
        Place(msg.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -104), new Vector2(1100, 40));
        hud.MessageLine = msg;

        // ---------- drones + time (top right)
        var tr = Img(root, "Stats Panel", _round, Panel, true);
        Place(tr.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-34, -31), new Vector2(340, 118));
        var di = Img(tr.transform, "Drone Icon", _drone, new Color(1f, 0.45f, 0.35f));
        Place(di.rectTransform, new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(38, -36), new Vector2(34, 34));
        var dl = Text(tr.transform, "Drones Label", "DRONES DOWN", 26, Dim, TextAlignmentOptions.Left, _thin);
        Place(dl.rectTransform, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(66, -36), new Vector2(200, 36));
        var dv = Text(tr.transform, "Drones Value", "0 / 5", 31, Color.white, TextAlignmentOptions.Right, _outline);
        Place(dv.rectTransform, new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-22, -36), new Vector2(110, 36));
        hud.DronesValue = dv;
        var ci = Img(tr.transform, "Clock Icon", _clock, Dim);
        Place(ci.rectTransform, new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(38, -84), new Vector2(30, 30));
        var tl = Text(tr.transform, "Time Label", "TIME", 26, Dim, TextAlignmentOptions.Left, _thin);
        Place(tl.rectTransform, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(66, -84), new Vector2(200, 36));
        var tv = Text(tr.transform, "Time Value", "00:00", 31, Color.white, TextAlignmentOptions.Right, _outline);
        Place(tv.rectTransform, new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-22, -84), new Vector2(130, 36));
        hud.TimeValue = tv;

        // ---------- crosshair + hit marker
        var cross = new GameObject("Crosshair", typeof(RectTransform)).GetComponent<RectTransform>();
        cross.SetParent(root, false);
        Place(cross, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10));
        var bars = new List<RectTransform>();
        var crossImgs = new List<Image>();
        Vector2[] sizes = { new Vector2(4, 16), new Vector2(4, 16), new Vector2(16, 4), new Vector2(16, 4) };
        string[] names = { "Up", "Down", "Left", "Right" };
        for (int i = 0; i < 4; i++)
        {
            var b = Img(cross, names[i], _white, Color.white);
            b.raycastTarget = false;
            Place(b.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, sizes[i]);
            var o = b.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0, 0, 0, 0.75f);
            o.effectDistance = new Vector2(1.5f, -1.5f);
            bars.Add(b.rectTransform);
            crossImgs.Add(b);
        }
        var dot = Img(cross, "Dot", _white, Color.white);
        Place(dot.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4, 4));
        dot.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.75f);
        crossImgs.Add(dot);
        hud.CrossBars = bars.ToArray();
        hud.CrossImages = crossImgs.ToArray();
        var hit = new GameObject("Hit Marker", typeof(RectTransform)).GetComponent<RectTransform>();
        hit.SetParent(root, false);
        Place(hit, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10));
        hit.localRotation = Quaternion.Euler(0, 0, 45);
        for (int i = 0; i < 4; i++)
        {
            var b = Img(hit, "Tick " + names[i], _white, Color.white);
            Place(b.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new[] { new Vector2(0, 17), new Vector2(0, -17), new Vector2(-17, 0), new Vector2(17, 0) }[i], sizes[i] * 1.1f);
            b.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.75f);
        }
        hud.HitMarker = hit;

        // ---------- toast
        var toast = new GameObject("Toast", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
        toast.SetParent(root, false);
        Place(toast, new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -280), new Vector2(1000, 120));
        var tt = Text(toast, "Title", "+1 POWER CELL", 54, Green, TextAlignmentOptions.Center, _outline);
        Place(tt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 22), new Vector2(1000, 64));
        var ts = Text(toast, "Subtitle", "3 more to go!", 32, Color.white, TextAlignmentOptions.Center, _outline);
        Place(ts.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -28), new Vector2(1000, 40));
        hud.Toast = toast.GetComponent<CanvasGroup>();
        hud.Toast.blocksRaycasts = false;
        hud.ToastTitle = tt;
        hud.ToastSub = ts;

        // ---------- controls hint (bottom left)
        var hint = Img(root, "Controls Hint", _round, new Color(0.063f, 0.078f, 0.118f, 0.6f), true);
        Place(hint.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(34, 34), new Vector2(1010, 48));
        var hintText = Text(hint.transform, "Text", "<color=#FFD15C>WASD</color> move    <color=#FFD15C>MOUSE</color> aim    <color=#FFD15C>LEFT CLICK</color> shoot    <color=#FFD15C>SPACE</color> jump    <color=#FFD15C>SHIFT</color> sprint    <color=#FFD15C>ESC</color> pause", 23, new Color(0.9f, 0.92f, 0.95f), TextAlignmentOptions.Center, _thin);
        Stretch(hintText.rectTransform);
        hintText.richText = true;
        hud.ControlsHint = hint.gameObject.AddComponent<CanvasGroup>();
        hud.ControlsHint.blocksRaycasts = false;

        // ---------- pause screen
        var pause = Overlay(root, "Pause Screen", 0.55f);
        var pt = Text(pause.transform, "Title", "PAUSED", 110, Gold, TextAlignmentOptions.Center, _outline);
        Place(pt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(1000, 130));
        var ps = Text(pause.transform, "Sub", "Click to continue", 38, Color.white, TextAlignmentOptions.Center, _outline);
        Place(ps.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -50), new Vector2(1000, 50));
        pause.GetComponent<Image>().raycastTarget = false; // clicks outside the button resume the game
        var gb = Img(pause.transform, "Graphics Button", _round, new Color(0.063f, 0.078f, 0.118f, 0.92f), true);
        Place(gb.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -150), new Vector2(420, 70));
        gb.raycastTarget = true;
        var gbtn = gb.gameObject.AddComponent<Button>();
        gbtn.targetGraphic = gb;
        gb.gameObject.AddComponent<LHUiButton>();
        var gl = Text(gb.transform, "Text", "GRAPHICS:  HIGH", 32, Color.white, TextAlignmentOptions.Center, _thin);
        gl.richText = true;
        Stretch(gl.rectTransform);
        var gh = Text(pause.transform, "Graphics Hint", "Use LOW if the game feels slow", 22, new Color(1f, 1f, 1f, 0.6f), TextAlignmentOptions.Center, _thin);
        Place(gh.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -206), new Vector2(700, 30));
        hud.GraphicsButton = gbtn;
        hud.GraphicsLabel = gl;
        hud.Pause = pause.GetComponent<CanvasGroup>();
        hud.Pause.blocksRaycasts = true;

        // ---------- end screen
        var end = Overlay(root, "End Screen", 0.6f);
        var card = Img(end.transform, "Card", _round, new Color(0.063f, 0.078f, 0.118f, 0.96f), true);
        Place(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(780, 820));
        var cardLine = Img(card.transform, "Outline", _roundOutline, Green, true);
        Stretch(cardLine.rectTransform);
        cardLine.raycastTarget = false;
        var et = Text(card.transform, "Title", "YOU ESCAPED!", 104, Green, TextAlignmentOptions.Center, _outline);
        Place(et.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -100), new Vector2(760, 120));
        var es = Text(card.transform, "Sub", "The gate is open and you made it out.", 33, Color.white, TextAlignmentOptions.Center, _thin);
        Place(es.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -182), new Vector2(740, 44));
        string[] rows = { "Time", "Power cells", "Drones destroyed", "Health left" };
        var vals = new List<TMP_Text>();
        for (int i = 0; i < rows.Length; i++)
        {
            var row = Img(card.transform, "Row " + rows[i], _round, new Color(1f, 1f, 1f, 0.07f), true);
            Place(row.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -278 - i * 80), new Vector2(600, 64));
            var k = Text(row.transform, "Label", rows[i], 34, new Color(0.82f, 0.85f, 0.88f), TextAlignmentOptions.Left, _thin);
            Place(k.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(30, 0), new Vector2(360, 50));
            var v = Text(row.transform, "Value", "0", 38, Color.white, TextAlignmentOptions.Right, _outline);
            Place(v.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-30, 0), new Vector2(220, 50));
            vals.Add(v);
        }
        var stars = new List<Image>();
        for (int i = 0; i < 3; i++)
        {
            var s = Img(card.transform, "Star " + (i + 1), _star, Gold);
            float size = i == 1 ? 84 : 66;
            Place(s.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 92, 210), new Vector2(size, size));
            stars.Add(s);
        }
        var btn = Img(card.transform, "Button", _round, Gold, true);
        Place(btn.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, 100), new Vector2(600, 92));
        btn.raycastTarget = true;
        var button = btn.gameObject.AddComponent<Button>();
        button.targetGraphic = btn;
        btn.gameObject.AddComponent<LHUiButton>();
        var bt = Text(btn.transform, "Text", "PLAY AGAIN", 44, new Color(0.17f, 0.12f, 0.04f), TextAlignmentOptions.Center, null);
        Stretch(bt.rectTransform);
        hud.End = end.GetComponent<CanvasGroup>();
        hud.EndCard = card.rectTransform;
        hud.EndCardOutline = cardLine;
        hud.EndTitle = et;
        hud.EndSub = es;
        hud.EndStatValues = vals.ToArray();
        hud.EndStars = stars.ToArray();
        hud.EndButton = button;
        hud.EndButtonText = bt;
        hud.EndButtonImage = btn;
        end.SetActive(false);

        // ---------- title / intro screen
        var intro = Overlay(root, "Title Screen", 0.62f);
        var title = Text(intro.transform, "Title", "LONE HERO", 150, Gold, TextAlignmentOptions.Center, _outline);
        Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 350), new Vector2(1400, 170));
        var tag = Text(intro.transform, "Tagline", "Stranded in the forest arena. Outnumbered. Alone.", 38, Color.white, TextAlignmentOptions.Center, _outline);
        Place(tag.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 252), new Vector2(1400, 50));
        var mission = Img(intro.transform, "Mission Card", _round, new Color(0.063f, 0.078f, 0.118f, 0.92f), true);
        Place(mission.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -12), new Vector2(900, 420));
        var mt = Text(mission.transform, "Heading", "MISSION", 36, Gold, TextAlignmentOptions.Center, _outline);
        Place(mt.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -48), new Vector2(600, 44));
        string[] lines = { "Find the 4 power cells hidden around the forest", "Collect all 4 to unlock the exit gate", "Avoid or destroy the patrol drones", "Escape through the gate!" };
        for (int i = 0; i < lines.Length; i++)
        {
            float y = -112 - i * 62;
            Image icon;
            if (i == 0) { icon = Img(mission.transform, "Icon", _cellOn, Color.white); icon.preserveAspect = true; Place(icon.rectTransform, new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(76, y), new Vector2(28, 40)); }
            else if (i == 1) { icon = Img(mission.transform, "Icon", _diamond, Green); Place(icon.rectTransform, new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(76, y), new Vector2(34, 34)); }
            else if (i == 2) { icon = Img(mission.transform, "Icon", _drone, new Color(1f, 0.45f, 0.35f)); Place(icon.rectTransform, new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(76, y), new Vector2(36, 36)); }
            else { icon = Img(mission.transform, "Icon", _arrow, Gold); icon.rectTransform.localRotation = Quaternion.Euler(0, 0, -90); Place(icon.rectTransform, new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(76, y), new Vector2(34, 34)); }
            var l = Text(mission.transform, "Line " + (i + 1), lines[i], 32, Color.white, TextAlignmentOptions.Left, _thin);
            Place(l.rectTransform, new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(118, y), new Vector2(760, 44));
        }
        var ctl = Text(mission.transform, "Controls", "WASD move  ·  Mouse aim  ·  Left click shoot  ·  Space jump  ·  Shift sprint", 25, new Color(0.78f, 0.82f, 0.86f), TextAlignmentOptions.Center, _thin);
        Place(ctl.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, 42), new Vector2(860, 36));
        var sb = Img(intro.transform, "Start Button", _round, Gold, true);
        Place(sb.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -330), new Vector2(420, 100));
        sb.raycastTarget = true;
        var startBtn = sb.gameObject.AddComponent<Button>();
        startBtn.targetGraphic = sb;
        sb.gameObject.AddComponent<LHUiButton>();
        var sbt = Text(sb.transform, "Text", "CLICK TO START", 46, new Color(0.17f, 0.12f, 0.04f), TextAlignmentOptions.Center, null);
        Stretch(sbt.rectTransform);
        hud.Intro = intro.GetComponent<CanvasGroup>();
        hud.StartButton = startBtn;

        // runtime-only pieces start hidden so the editor view stays clean
        hud.Toast.alpha = 0f;
        pause.SetActive(false);
        hit.gameObject.SetActive(false);

        // switch the old UI off (kept in the scene)
        GameObject oldCanvas = FindIncludingInactive("Canvas");
        if (oldCanvas != null) oldCanvas.SetActive(false);
        cgo.SetActive(true);

        EditorUtility.SetDirty(hud);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Polish] New UI built (old UI 'Canvas' switched off - Tools > Polish > Use Old UI brings it back).");
    }

    [MenuItem("Tools/Polish/Use Old UI")]
    public static void UseOld() { SwitchUi(false); }

    [MenuItem("Tools/Polish/Use New UI")]
    public static void UseNew() { SwitchUi(true); }

    static void SwitchUi(bool newUi)
    {
        GameObject hud = FindIncludingInactive(HudName);
        GameObject oldCanvas = FindIncludingInactive("Canvas");
        if (hud == null) { EditorUtility.DisplayDialog("Polish", "Build the new UI first (Tools > Polish > 3).", "OK"); return; }
        hud.SetActive(newUi);
        if (oldCanvas != null) oldCanvas.SetActive(!newUi);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        Debug.Log("[Polish] Now using the " + (newUi ? "NEW" : "OLD") + " UI.");
    }

    // ------------------------------------------------------------------ helpers

    static GameObject FindIncludingInactive(string name)
    {
        foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (go.name == name) return go;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (t.name == name && t.parent == null) return t.gameObject;
        }
        return null;
    }

    static Sprite LoadSprite(string file, Vector4 border = default)
    {
        string path = U + file;
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti != null)
        {
            bool changed = ti.textureType != TextureImporterType.Sprite || ti.spriteBorder != border || ti.mipmapEnabled;
            if (changed)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.spriteBorder = border;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                var settings = new TextureImporterSettings();
                ti.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                ti.SetTextureSettings(settings);
                ti.SaveAndReimport();
            }
        }
        var sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sp == null) Debug.LogError("[Polish] Missing sprite " + path);
        return sp;
    }

    static void LoadAssets()
    {
        _font = MakeFont();
        _outline = AssetDatabase.LoadAssetAtPath<Material>("Assets/Polish/Resources/LHFontOutline.mat");
        _thin = AssetDatabase.LoadAssetAtPath<Material>("Assets/Polish/Resources/LHFontThin.mat");
        Vector4 b = new Vector4(22, 22, 22, 22);
        _round = LoadSprite("ui_round.png", b);
        _roundOutline = LoadSprite("ui_round_outline.png", b);
        _white = LoadSprite("ui_white.png");
        _heart = LoadSprite("ui_heart.png");
        _cellOn = LoadSprite("ui_cell_on.png");
        _cellOff = LoadSprite("ui_cell_off.png");
        _diamond = LoadSprite("ui_diamond.png");
        _arrow = LoadSprite("ui_arrow.png");
        _star = LoadSprite("ui_star.png");
        _drone = LoadSprite("ui_drone.png");
        _clock = LoadSprite("ui_clock.png");
        _vignette = LoadSprite("ui_vignette.png");
    }

    static Image Img(Transform parent, string name, Sprite sprite, Color color, bool sliced = false)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.layer = LayerMask.NameToLayer("UI");
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        if (sliced) { img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1.4f; }
        return img;
    }

    static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align, Material mat)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.layer = LayerMask.NameToLayer("UI");
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<TextMeshProUGUI>();
        t.font = _font;
        if (mat != null) t.fontSharedMaterial = mat;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.enableWordWrapping = false;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        return t;
    }

    static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0.5f);
    }

    static GameObject Overlay(Transform parent, string name, float darkness)
    {
        var img = Img(parent, name, _white, new Color(0.03f, 0.04f, 0.07f, darkness));
        img.raycastTarget = true;
        Stretch(img.rectTransform);
        img.gameObject.AddComponent<CanvasGroup>();
        return img.gameObject;
    }
}
