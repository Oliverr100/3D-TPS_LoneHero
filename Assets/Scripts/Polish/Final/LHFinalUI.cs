using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// FINAL UI (Lone Hero): added next to the new UI (LH HUD) when the scene loads. The game rules are not
/// touched - this replaces the title, pause and end screens with fuller ones and adds UI around the HUD:
///   - MAIN MENU: PLAY / SETTINGS / QUIT (QUIT hidden on the web), best-run card, mission card, controls row
///   - MISSION START: 3-2-1 with a ring and a mission card, the HUD fades in, then GO!
///   - HUD extras: LOW HEALTH chip, ALARM banner, best escape time, kill feed, tidy markers (no overlap)
///   - PAUSE: RESUME / RESTART / SETTINGS / MAIN MENU with the run so far; SETTINGS card
///   - RESULTS: time counts up, stars stamp in with their goals, 5 stat tiles, NEW BEST TIME
///   - layered music (explore + action) that follows the danger
/// </summary>
public class LHFinalUI : MonoBehaviour
{
    private enum Phase { Starting, Menu, Countdown, Play, Ended }

    private LHHud hud;
    private GameBehavior game;
    private CameraBehavior cam;
    private LHFinalKit k;
    private LHMusic music;
    private Phase phase = Phase.Starting;

    // base values of the game (settings scale these)
    private float baseSens = -1f, baseShakeAngle, baseShakeOffset;
    private readonly Dictionary<AudioSource, float> ambience = new Dictionary<AudioSource, float>();

    // hud panels hidden on the menu
    private readonly List<CanvasGroup> hudGroups = new List<CanvasGroup>();
    private CanvasGroup markerGroup;

    // canvases
    private RectTransform overlay, menuRoot, countRoot, pauseRoot, settingsRoot;
    private CanvasGroup menuGroup, countGroup;
    private LHSettingsPanel settings;
    private Image settingsShade;
    private bool settingsFromMenu;

    // countdown
    private TextMeshProUGUI countText;
    private Image countRing;

    // hud extras
    private RectTransform lowChip, bestPill, alarm, resumePrompt, feedRoot;
    private CanvasGroup lowGroup, alarmGroup, promptGroup;
    private float alarmTime = -10f;
    private int lastDefeated, lastItems;

    private class FeedEntry { public RectTransform rt; public CanvasGroup g; public float born; }
    private readonly List<FeedEntry> feed = new List<FeedEntry>();

    // pause
    private bool pauseShown, resumeRequested;
    private float resumeTime;
    private TextMeshProUGUI pauseChips;

    // results
    private float endTime;

    public void Init(LHHud h) { hud = h; }

    private void Start()
    {
        StartCoroutine(Setup());
    }

    private void OnDestroy()
    {
        LHSettings.Changed -= ApplySettings;
        if (game != null)
        {
            game.Message -= OnMessage;
            game.ItemsChanged -= OnItems;
            game.HPChanged -= OnHp;
            game.EnemiesChanged -= OnEnemies;
            game.GameEnded -= OnEnded;
        }
    }

    private IEnumerator Setup()
    {
        yield return null;   // LHHud.Start has decided: title screen, or straight into the game after a restart

        k = LHFinal.Kit;
        game = hud.Game;
        cam = CameraBehavior.Instance != null ? CameraBehavior.Instance : FindObjectOfType<CameraBehavior>();
        if (cam != null)
        {
            baseSens = cam.MouseSensitivity;
            baseShakeAngle = cam.ShakeMaxAngle;
            baseShakeOffset = cam.ShakeMaxOffset;
        }
        foreach (var s in FindObjectsOfType<AudioSource>(true))
            if (s.clip != null && s.loop && s.gameObject.name.ToLowerInvariant().Contains("ambien")) ambience[s] = s.volume;

        lastDefeated = game.EnemiesDefeated;
        lastItems = game.Items;
        game.Message += OnMessage;
        game.ItemsChanged += OnItems;
        game.HPChanged += OnHp;
        game.EnemiesChanged += OnEnemies;
        game.GameEnded += OnEnded;
        LHSettings.Changed += ApplySettings;

        // the old title / pause / end screens stay in the scene (LHHud still drives them) but are not drawn
        if (hud.Intro != null) hud.Intro.transform.localScale = Vector3.zero;
        if (hud.Pause != null) hud.Pause.transform.localScale = Vector3.zero;
        if (hud.End != null) hud.End.transform.localScale = Vector3.zero;

        foreach (var rt in new[] { hud.StatusPanel, hud.ObjectivePill,
                                   hud.DronesValue != null ? hud.DronesValue.transform.parent as RectTransform : null,
                                   hud.MessageLine != null ? hud.MessageLine.rectTransform : null })
            if (rt != null) hudGroups.Add(LHUI.Group(rt));
        if (hud.MarkerTemplate != null) markerGroup = LHUI.Group(hud.MarkerTemplate.parent);

        music = gameObject.AddComponent<LHMusic>();
        BuildOverlay();
        BuildPause();
        BuildSettings();
        ApplySettings();

        if (!game.Started && !game.IsOver) ShowMenu();
        else StartCoroutine(Countdown());
    }

    // =================================================================== settings

    private void ApplySettings()
    {
        LHAudio.Volume = LHSettings.Sfx;
        foreach (var kv in ambience) if (kv.Key != null) kv.Key.volume = kv.Value * LHSettings.Sfx;
        if (cam != null && baseSens > 0f)
        {
            cam.MouseSensitivity = baseSens * LHSettings.SensitivityMultiplier;
            cam.InvertY = LHSettings.InvertY;
            cam.ShakeMaxAngle = LHSettings.Shake ? baseShakeAngle : 0f;
            cam.ShakeMaxOffset = LHSettings.Shake ? baseShakeOffset : 0f;
        }
        if (markerGroup != null) markerGroup.alpha = LHSettings.Markers ? 1f : 0f;
    }

    private void BuildSettings()
    {
        var c = LHUI.Canvas("LH Settings", 40, transform);
        settingsRoot = (RectTransform)c.transform;
        settingsShade = LHUI.Solid(LHUI.Stretch(LHUI.Node("Shade", settingsRoot)), new Color(0.02f, 0.03f, 0.05f, 0.88f), true);
        settings = LHSettingsPanel.Create(settingsRoot, Vector2.zero);
        settings.Closed = OnSettingsClosed;
        settingsRoot.gameObject.SetActive(false);
    }

    private void OpenSettings(bool fromMenu)
    {
        settingsFromMenu = fromMenu;
        settingsRoot.gameObject.SetActive(true);
        settingsShade.enabled = fromMenu;
        ((RectTransform)settings.transform).anchoredPosition = fromMenu ? new Vector2(0f, -10f) : new Vector2(380f, -7f);
        if (fromMenu) hud.enabled = false;   // so ENTER / SPACE on the title cannot start the game behind the settings
        settings.Open();
    }

    private void OnSettingsClosed()
    {
        settingsRoot.gameObject.SetActive(false);
        if (settingsFromMenu) hud.enabled = true;
    }

    // =================================================================== menu

    private void ShowMenu()
    {
        phase = Phase.Menu;
        music.mode = LHMusic.Mode.Menu;
        foreach (var g in hudGroups) g.alpha = 0f;

        var c = LHUI.Canvas("LH Main Menu", 20, transform);
        menuRoot = (RectTransform)c.transform;
        menuGroup = LHUI.Group(menuRoot);

        // darken the left side so the menu reads well, the hero stays visible on the right
        var shade = LHUI.Stretch(LHUI.Node("Left Shade", menuRoot));
        shade.anchorMax = new Vector2(0.72f, 1f);
        LHUI.Img(shade, LHUI.Gradient, new Color(0.03f, 0.04f, 0.07f, 0.9f)).preserveAspect = false;
        var bottom = LHUI.Node("Bottom Shade", menuRoot);
        bottom.anchorMin = Vector2.zero;
        bottom.anchorMax = new Vector2(1f, 0f);
        bottom.pivot = new Vector2(0.5f, 0f);
        bottom.anchoredPosition = Vector2.zero;
        bottom.sizeDelta = new Vector2(0f, 150f);
        LHUI.Solid(bottom, new Color(0.03f, 0.04f, 0.07f, 0.55f));

        LHUI.Text(LHUI.TopLeft(LHUI.Node("Title", menuRoot), new Vector2(112f, -70f), new Vector2(1100f, 220f)), "LONE HERO", 184f, LHUI.Gold, TextAlignmentOptions.Left);
        LHUI.Text(LHUI.TopLeft(LHUI.Node("Tagline", menuRoot), new Vector2(122f, -280f), new Vector2(1000f, 56f)),
                  "Stranded in the forest arena. Outnumbered. Alone.", 40f, Color.white, TextAlignmentOptions.Left);

        var play = LHUI.Button(menuRoot, "PLAY", new Vector2(516f, 104f), 58f, LHUI.ButtonStyle.Gold, () => hud.StartGame(), TextAlignmentOptions.Left);
        LHUI.TopLeft((RectTransform)play.transform, new Vector2(122f, -380f), new Vector2(516f, 104f));
        var arrow = LHUI.Img(LHUI.Place(LHUI.Node("Arrow", play.transform), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-56f, 0f), new Vector2(40f, 40f)), k.arrow, LHUI.Ink);
        arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f);

        var set = LHUI.Button(menuRoot, "SETTINGS", new Vector2(516f, 104f), 52f, LHUI.ButtonStyle.Slate, () => OpenSettings(true), TextAlignmentOptions.Left);
        LHUI.TopLeft((RectTransform)set.transform, new Vector2(122f, -506f), new Vector2(516f, 104f));
#if !UNITY_WEBGL || UNITY_EDITOR
        var quit = LHUI.Button(menuRoot, "QUIT", new Vector2(516f, 104f), 52f, LHUI.ButtonStyle.Slate, Quit, TextAlignmentOptions.Left);
        LHUI.TopLeft((RectTransform)quit.transform, new Vector2(122f, -632f), new Vector2(516f, 104f));
        float hintY = -768f;
#else
        float hintY = -642f;
#endif
        LHUI.Text(LHUI.TopLeft(LHUI.Node("Hint", menuRoot), new Vector2(126f, hintY), new Vector2(700f, 40f)),
                  "press <color=#FFFFFF>ENTER</color> to play", 30f, LHUI.Dim, TextAlignmentOptions.Left, LHUI.Style.Thin);

        BuildBestCard(menuRoot);
        BuildMissionCard(menuRoot);

        LHUI.KeyRow(menuRoot, new Vector2(0f, -470f), 26f, "#W", "#A", "#S", "#D", "MOVE", "|", "#MOUSE", "AIM", "|", "#LEFT CLICK", "SHOOT", "|",
                    "#SPACE", "JUMP", "|", "#SHIFT", "SPRINT", "|", "#ESC", "PAUSE");
        LHUI.Text(LHUI.Place(LHUI.Node("Credit", menuRoot), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 14f), new Vector2(400f, 36f)),
                  "by Oliver Tong", 26f, LHUI.Dim, TextAlignmentOptions.Right, LHUI.Style.Thin);

        StartCoroutine(MenuIn());
    }

    private void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void BuildBestCard(RectTransform parent)
    {
        var card = LHUI.TopRight(LHUI.Node("Best Run", parent), new Vector2(-96f, -96f), new Vector2(530f, 340f));
        LHUI.Panel9(card, new Color(0.063f, 0.078f, 0.118f, 0.86f));
        LHUI.Text(LHUI.TopLeft(LHUI.Node("Title", card), new Vector2(36f, -22f), new Vector2(400f, 60f)), "BEST RUN", 44f, LHUI.Gold, TextAlignmentOptions.Left);

        float best = LHRecords.BestTime;
        Row(card, -110f, k.clock, LHUI.Dim, "Fastest escape", best > 0f ? LHUI.Clock(best) : "--:--");
        Row(card, -170f, k.drone, LHUI.DroneRed, "Most drones", LHRecords.MostDrones.ToString());

        int stars = LHRecords.BestStars;
        for (int i = 0; i < 3; i++)
        {
            var st = LHUI.Img(LHUI.TopLeft(LHUI.Node("Star " + (i + 1), card), new Vector2(52f + i * 96f, -214f), new Vector2(78f, 78f)), k.star,
                              i < stars ? LHUI.Gold : new Color(1f, 1f, 1f, 0.16f));
            st.preserveAspect = true;
        }
        LHUI.Text(LHUI.TopLeft(LHUI.Node("Stars", card), new Vector2(350f, -232f), new Vector2(150f, 44f)), stars + " / 3", 32f, LHUI.Dim, TextAlignmentOptions.Left, LHUI.Style.Thin);
        if (!LHRecords.HasEscape)
            LHUI.Text(LHUI.TopLeft(LHUI.Node("None", card), new Vector2(38f, -296f), new Vector2(460f, 36f)), "no escape yet - be the first!", 26f, LHUI.Dim, TextAlignmentOptions.Left, LHUI.Style.Thin);
    }

    private void Row(RectTransform card, float y, Sprite icon, Color iconColor, string label, string value)
    {
        LHUI.Img(LHUI.TopLeft(LHUI.Node(label + " Icon", card), new Vector2(38f, y), new Vector2(42f, 42f)), icon, iconColor);
        LHUI.Text(LHUI.TopLeft(LHUI.Node(label, card), new Vector2(96f, y + 2f), new Vector2(300f, 44f)), label, 36f, Color.white, TextAlignmentOptions.Left, LHUI.Style.Thin);
        LHUI.Text(LHUI.TopRight(LHUI.Node(label + " Value", card), new Vector2(-36f, y + 2f), new Vector2(170f, 48f)), value, 44f, Color.white, TextAlignmentOptions.Right);
    }

    private void BuildMissionCard(RectTransform parent)
    {
        var card = LHUI.TopRight(LHUI.Node("Mission", parent), new Vector2(-96f, -460f), new Vector2(530f, 362f));
        LHUI.Panel9(card, new Color(0.063f, 0.078f, 0.118f, 0.86f));
        LHUI.Text(LHUI.TopLeft(LHUI.Node("Title", card), new Vector2(36f, -22f), new Vector2(400f, 60f)), "MISSION", 44f, LHUI.Gold, TextAlignmentOptions.Left);
        int max = game != null ? game.MaxItems : 4;
        string[] lines = { "Find the " + max + " power cells", "Collect all " + max + " to open the gate", "Each cell sets off an alarm", "Escape through the gate!" };
        for (int i = 0; i < lines.Length; i++)
        {
            float y = -104f - i * 62f;
            if (i == 0) LHUI.Img(LHUI.TopLeft(LHUI.Node("Icon", card), new Vector2(42f, y), new Vector2(30f, 44f)), k.cellOn, Color.white);
            else if (i == 1) LHUI.Img(LHUI.TopLeft(LHUI.Node("Icon", card), new Vector2(38f, y + 2f), new Vector2(38f, 38f)), k.diamond, LHUI.Green);
            else if (i == 2) LHUI.Img(LHUI.TopLeft(LHUI.Node("Icon", card), new Vector2(38f, y + 2f), new Vector2(38f, 38f)), k.drone, LHUI.DroneRed);
            else
            {
                var a = LHUI.Img(LHUI.TopLeft(LHUI.Node("Icon", card), new Vector2(38f, y + 2f), new Vector2(38f, 38f)), k.arrow, LHUI.Gold);
                a.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                a.rectTransform.anchoredPosition = new Vector2(57f, y - 17f);
                a.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f);
            }
            LHUI.Text(LHUI.TopLeft(LHUI.Node("Line " + (i + 1), card), new Vector2(96f, y + 2f), new Vector2(420f, 44f)), lines[i], 33f, Color.white, TextAlignmentOptions.Left, LHUI.Style.Thin);
        }
    }

    private IEnumerator MenuIn()
    {
        float t = 0f;
        while (t < 0.5f && phase == Phase.Menu)
        {
            t += Time.unscaledDeltaTime;
            menuGroup.alpha = LHUI.EaseOut(t / 0.5f);
            yield return null;
        }
        if (phase == Phase.Menu) menuGroup.alpha = 1f;
    }

    // =================================================================== countdown

    private void BuildOverlay()
    {
        var c = LHUI.Canvas("LH Overlay", 15, transform);
        overlay = (RectTransform)c.transform;

        // countdown
        countRoot = LHUI.Stretch(LHUI.Node("Countdown", overlay));
        countGroup = LHUI.Group(countRoot);
        countGroup.blocksRaycasts = false;
        var vig = LHUI.Stretch(LHUI.Node("Shade", countRoot));
        LHUI.Solid(vig, new Color(0f, 0f, 0f, 0.25f));
        var chip = LHUI.At(LHUI.Node("Mission Start", countRoot), new Vector2(0f, 390f), new Vector2(340f, 64f));
        LHUI.Panel9(chip, new Color(0.063f, 0.078f, 0.118f, 0.9f));
        LHUI.Text(LHUI.Stretch(LHUI.Node("Text", chip)), "MISSION START", 38f, LHUI.Gold, TextAlignmentOptions.Center, LHUI.Style.Plain);
        var ringBg = LHUI.Img(LHUI.At(LHUI.Node("Ring Back", countRoot), new Vector2(0f, 150f), new Vector2(270f, 270f)), LHUI.Ring, new Color(1f, 1f, 1f, 0.16f));
        ringBg.preserveAspect = false;
        countRing = LHUI.Img(LHUI.At(LHUI.Node("Ring", countRoot), new Vector2(0f, 150f), new Vector2(270f, 270f)), LHUI.Ring, LHUI.Gold);
        countRing.preserveAspect = false;
        countRing.type = Image.Type.Filled;
        countRing.fillMethod = Image.FillMethod.Radial360;
        countRing.fillOrigin = (int)Image.Origin360.Top;
        countRing.fillClockwise = false;
        countText = LHUI.Text(LHUI.At(LHUI.Node("Number", countRoot), new Vector2(0f, 150f), new Vector2(600f, 300f)), "3", 230f, LHUI.Gold);

        int max = game != null ? game.MaxItems : 4;
        var card = LHUI.At(LHUI.Node("Mission Card", countRoot), new Vector2(0f, -150f), new Vector2(680f, 136f));
        LHUI.Panel9(card, new Color(0.063f, 0.078f, 0.118f, 0.88f));
        LHUI.Text(LHUI.TopMid(LHUI.Node("Title", card), new Vector2(0f, -40f), new Vector2(660f, 56f)), "FIND THE " + max + " POWER CELLS", 46f, Color.white);
        for (int i = 0; i < max; i++)
            LHUI.Img(LHUI.TopMid(LHUI.Node("Cell", card), new Vector2((i - (max - 1) * 0.5f) * 52f - 30f, -98f), new Vector2(26f, 38f)), i < game.Items ? k.cellOn : k.cellOff, Color.white);
        LHUI.Text(LHUI.TopMid(LHUI.Node("Count", card), new Vector2(max * 26f + 20f, -98f), new Vector2(120f, 40f)), game.Items + " / " + max, 30f, LHUI.Dim, TextAlignmentOptions.Left, LHUI.Style.Thin);
        countRoot.gameObject.SetActive(false);

        // HUD extras
        lowChip = LHUI.TopLeft(LHUI.Node("Low Health", overlay), new Vector2(34f, -230f), new Vector2(482f, 52f));
        LHUI.Panel9(lowChip, new Color(1f, 0.33f, 0.33f, 0.92f));
        LHUI.Text(LHUI.Stretch(LHUI.Node("Text", lowChip)), "LOW HEALTH - find a repair kit!", 30f, Color.white, TextAlignmentOptions.Center, LHUI.Style.Thin);
        lowGroup = LHUI.Group(lowChip);
        lowGroup.alpha = 0f;

        bestPill = LHUI.TopRight(LHUI.Node("Best Pill", overlay), new Vector2(-34f, -160f), new Vector2(340f, 52f));
        LHUI.Panel9(bestPill, LHUI.Panel);
        LHUI.Img(LHUI.LeftMid(LHUI.Node("Star", bestPill), new Vector2(20f, 0f), new Vector2(32f, 32f)), k.star, LHUI.Gold);
        LHUI.Text(LHUI.LeftMid(LHUI.Node("Label", bestPill), new Vector2(64f, 1f), new Vector2(170f, 40f)), "BEST ESCAPE", 26f, LHUI.Dim, TextAlignmentOptions.Left, LHUI.Style.Thin);
        LHUI.Text(LHUI.Place(LHUI.Node("Value", bestPill), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-22f, 1f), new Vector2(120f, 44f)),
                  LHUI.Clock(LHRecords.BestTime), 32f, LHUI.Gold, TextAlignmentOptions.Right);
        bestPill.gameObject.SetActive(false);

        alarm = LHUI.TopMid(LHUI.Node("Alarm", overlay), new Vector2(0f, -192f), new Vector2(760f, 66f));
        LHUI.Panel9(alarm, new Color(0.8f, 0.12f, 0.12f, 0.92f));
        LHUI.Text(LHUI.Stretch(LHUI.Node("Text", alarm)), "!  ALARM!  DRONES INCOMING  !", 42f, Color.white);
        alarmGroup = LHUI.Group(alarm);
        alarmGroup.alpha = 0f;

        feedRoot = LHUI.Stretch(LHUI.Node("Feed", overlay));

        resumePrompt = LHUI.At(LHUI.Node("Resume Prompt", overlay), new Vector2(0f, -150f), new Vector2(900f, 140f));
        LHUI.Text(LHUI.TopMid(LHUI.Node("Text", resumePrompt), new Vector2(0f, -40f), new Vector2(900f, 80f)), "CLICK TO PLAY", 64f, Color.white);
        LHUI.Text(LHUI.TopMid(LHUI.Node("Sub", resumePrompt), new Vector2(0f, -104f), new Vector2(900f, 40f)), "the game needs the mouse to aim", 28f, LHUI.Dim, TextAlignmentOptions.Center, LHUI.Style.Thin);
        promptGroup = LHUI.Group(resumePrompt);
        promptGroup.blocksRaycasts = false;
        promptGroup.interactable = false;
        promptGroup.alpha = 0f;
    }

    private IEnumerator Countdown()
    {
        phase = Phase.Countdown;
        music.mode = LHMusic.Mode.Play;

        // stop the game for the 3-2-1 (LHHud.StartGame has already locked the mouse and set the time scale)
        game.SetStarted(false);
        Time.timeScale = 0f;
        SetToastVisible(false);

        if (menuRoot != null) StartCoroutine(FadeOutAndDestroy(menuGroup, 0.35f));
        countRoot.gameObject.SetActive(true);
        countGroup.alpha = 1f;
        float t = 0f;
        foreach (var g in hudGroups) g.alpha = 0f;

        for (int n = 3; n >= 1; n--)
        {
            countText.text = n.ToString();
            LHAudio.Play("ui_click", 1f, 0f, 0.9f + (3 - n) * 0.12f);
            float s = 0f;
            while (s < 0.62f)
            {
                float dt = Time.unscaledDeltaTime;
                s += dt;
                t += dt;
                float e = LHUI.EaseOut(s / 0.25f);
                countText.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f, e);
                countText.alpha = Mathf.Lerp(0.2f, 1f, e);
                countRing.fillAmount = 1f - s / 0.62f;
                foreach (var g in hudGroups) g.alpha = Mathf.Clamp01(t / 0.8f);
                yield return null;
            }
        }

        countText.text = "GO!";
        countRing.fillAmount = 1f;
        LHAudio.Play("pickup", 1f, 0f, 1.15f);
        foreach (var g in hudGroups) g.alpha = 1f;
        game.SetStarted(true);
        Time.timeScale = 1f;
        SetToastVisible(true);
        phase = Phase.Play;
        bestPill.gameObject.SetActive(LHRecords.HasEscape);

        float f = 0f;
        while (f < 0.5f)
        {
            f += Time.unscaledDeltaTime;
            countGroup.alpha = 1f - LHUI.EaseOut(f / 0.5f);
            countText.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 1.5f, f / 0.5f);
            yield return null;
        }
        countRoot.gameObject.SetActive(false);
    }

    private void SetToastVisible(bool on)
    {
        if (hud.Toast == null) return;
        foreach (Transform c in hud.Toast.transform) c.gameObject.SetActive(on);
    }

    private IEnumerator FadeOutAndDestroy(CanvasGroup g, float duration)
    {
        float from = g.alpha, t = 0f;
        g.blocksRaycasts = false;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            g.alpha = Mathf.Lerp(from, 0f, t / duration);
            yield return null;
        }
        Destroy(g.gameObject);
    }

    // =================================================================== HUD events

    private void OnMessage(string text)
    {
        if (phase != Phase.Play || !text.StartsWith("ALARM")) return;
        alarmTime = Time.unscaledTime;
        LHAudio.Play("enemy_alert", 0.8f, 0f, 0.9f);
    }

    private void OnItems(int n, int max)
    {
        if (n > lastItems && phase == Phase.Play) AddFeed("POWER CELL", n + " / " + max, k.cellOn, Color.white);
        lastItems = n;
    }

    private void OnHp(int hp, int change)
    {
        if (change > 0 && phase == Phase.Play) AddFeed("REPAIRED", "+" + change, k.heart, LHUI.Green);
    }

    private void OnEnemies()
    {
        if (game.EnemiesDefeated > lastDefeated && phase == Phase.Play) AddFeed("DRONE DOWN", "+1", k.drone, LHUI.DroneRed);
        lastDefeated = game.EnemiesDefeated;
    }

    private void AddFeed(string label, string value, Sprite icon, Color iconColor)
    {
        var rt = LHUI.Place(LHUI.Node("Feed " + label, feedRoot), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-34f, 40f), new Vector2(340f, 56f));
        LHUI.Panel9(rt, LHUI.Panel);
        LHUI.Img(LHUI.LeftMid(LHUI.Node("Icon", rt), new Vector2(16f, 0f), new Vector2(34f, 34f)), icon, iconColor);
        LHUI.Text(LHUI.LeftMid(LHUI.Node("Label", rt), new Vector2(62f, 1f), new Vector2(200f, 44f)), label, 30f, Color.white, TextAlignmentOptions.Left, LHUI.Style.Thin);
        LHUI.Text(LHUI.Place(LHUI.Node("Value", rt), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 1f), new Vector2(110f, 44f)), value, 32f, LHUI.Gold, TextAlignmentOptions.Right);
        feed.Add(new FeedEntry { rt = rt, g = LHUI.Group(rt), born = Time.unscaledTime });
        while (feed.Count > 4)
        {
            Destroy(feed[0].rt.gameObject);
            feed.RemoveAt(0);
        }
    }

    private void UpdateFeed(bool visible)
    {
        float now = Time.unscaledTime;
        for (int i = feed.Count - 1; i >= 0; i--)
        {
            var e = feed[i];
            float age = now - e.born;
            if (age > 3.2f)
            {
                Destroy(e.rt.gameObject);
                feed.RemoveAt(i);
                continue;
            }
            int fromBottom = feed.Count - 1 - i;
            float y = 40f + fromBottom * 66f;
            float slide = 1f - LHUI.EaseOut(age / 0.25f);
            e.rt.anchoredPosition = new Vector2(-34f + slide * 120f, Mathf.Lerp(e.rt.anchoredPosition.y, y, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime)));
            e.g.alpha = (visible ? 1f : 0f) * Mathf.Clamp01(age / 0.15f) * Mathf.Clamp01((3.2f - age) / 0.4f);
        }
    }

    // =================================================================== pause

    private void BuildPause()
    {
        var c = LHUI.Canvas("LH Pause", 30, transform);
        pauseRoot = (RectTransform)c.transform;
        LHUI.Solid(LHUI.Stretch(LHUI.Node("Shade", pauseRoot)), new Color(0.02f, 0.03f, 0.05f, 0.86f), true);
        LHUI.Text(LHUI.TopLeft(LHUI.Node("Title", pauseRoot), new Vector2(128f, -132f), new Vector2(700f, 170f)), "PAUSED", 150f, LHUI.Gold, TextAlignmentOptions.Left);
        pauseChips = LHUI.Text(LHUI.TopLeft(LHUI.Node("Run", pauseRoot), new Vector2(134f, -306f), new Vector2(760f, 50f)), "", 34f, Color.white, TextAlignmentOptions.Left, LHUI.Style.Thin);

        string[] labels = { "RESUME", "RESTART", "SETTINGS", "MAIN MENU" };
        System.Action[] actions = { Resume, Restart, () => OpenSettings(false), ToMenu };
        for (int i = 0; i < labels.Length; i++)
        {
            var b = LHUI.Button(pauseRoot, labels[i], new Vector2(528f, 104f), 52f, i == 0 ? LHUI.ButtonStyle.Gold : LHUI.ButtonStyle.Slate, actions[i], TextAlignmentOptions.Left);
            LHUI.TopLeft((RectTransform)b.transform, new Vector2(134f, -392f - i * 128f), new Vector2(528f, 104f));
        }
        LHUI.Text(LHUI.TopLeft(LHUI.Node("Hint", pauseRoot), new Vector2(138f, -912f), new Vector2(800f, 40f)), "the game waits for you  -  RESUME grabs the mouse again", 28f, LHUI.Dim, TextAlignmentOptions.Left, LHUI.Style.Thin);
        pauseRoot.gameObject.SetActive(false);
    }

    private void ShowPause()
    {
        pauseShown = true;
        pauseRoot.gameObject.SetActive(true);
        string run = "<color=#FFFFFF99>TIME</color> " + LHUI.Clock(game.PlayTime)
                     + "     <color=#FFFFFF99>CELLS</color> " + game.Items + " / " + game.MaxItems
                     + "     <color=#FFFFFF99>DRONES</color> " + game.EnemiesDefeated + " / " + Mathf.Max(game.EnemiesTotal, game.EnemiesDefeated);
        pauseChips.text = run;
        foreach (var g in hudGroups) g.alpha = 0f;
        music.Duck(0.4f);
        StartCoroutine(Pop(pauseRoot, 0.2f));
    }

    private void HidePause()
    {
        pauseShown = false;
        pauseRoot.gameObject.SetActive(false);
        if (settings.IsOpen) settings.Close();
        if (phase == Phase.Play) foreach (var g in hudGroups) g.alpha = 1f;
        music.Duck(1f);
    }

    private void Resume()
    {
        resumeRequested = true;
        resumeTime = Time.unscaledTime;
        if (settings.IsOpen) settings.Close();
        pauseRoot.gameObject.SetActive(false);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Restart()
    {
        LHSettings.Save();
        LHHud.SkipIntroNextLoad = true;
        game.RestartScene();
    }

    private void ToMenu()
    {
        LHSettings.Save();
        LHHud.SkipIntroNextLoad = false;
        game.RestartScene();
    }

    private IEnumerator Pop(RectTransform rt, float duration)
    {
        var g = LHUI.Group(rt);
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            g.alpha = LHUI.EaseOut(t / duration);
            yield return null;
        }
        g.alpha = 1f;
    }

    // =================================================================== results

    private void OnEnded(bool won)
    {
        phase = Phase.Ended;
        endTime = Time.unscaledTime;
        if (pauseShown) HidePause();
        if (settings.IsOpen) settings.Close();
        settingsRoot.gameObject.SetActive(false);
        promptGroup.alpha = 0f;
        alarmGroup.alpha = 0f;
        lowGroup.alpha = 0f;
        bestPill.gameObject.SetActive(false);
        music.mode = LHMusic.Mode.End;

        // stars, exactly like the game's own end screen
        bool[] earned = { won, game.HP * 2 >= game.MaxHP, game.EnemiesDefeated >= 3 };
        string[] goals = { "Escaped", "Half health left", "3+ drones down" };
        LHChallenge ch = LHChallenge.Active ? LHChallenge.Current : null;
        if (ch != null)
        {
            earned = new[] { won, won && game.PlayTime <= ch.ParTime, game.EnemiesDefeated >= ch.StarDrones };
            goals = new[] { "Escaped", "Under " + LHUI.Clock(ch.ParTime), ch.StarDrones + "+ drones down" };
        }
        int starCount = 0;
        if (won) foreach (bool e in earned) if (e) starCount++;

        // records
        float oldBest = LHRecords.BestTime;
        bool newBest = won && (oldBest <= 0f || game.PlayTime < oldBest);
        LHRecords.Runs = LHRecords.Runs + 1;
        LHRecords.MostDrones = Mathf.Max(LHRecords.MostDrones, game.EnemiesDefeated);
        if (newBest) LHRecords.BestTime = game.PlayTime;
        if (won) LHRecords.BestStars = Mathf.Max(LHRecords.BestStars, starCount);
        PlayerPrefs.Save();

        StartCoroutine(Results(won, earned, goals, oldBest, newBest));
    }

    private static string Seconds(int n) => n + (n == 1 ? " second" : " seconds");

    private IEnumerator Results(bool won, bool[] earned, string[] goals, float oldBest, bool newBest)
    {
        var c = LHUI.Canvas("LH Results", 35, transform);
        var root = (RectTransform)c.transform;
        var shade = LHUI.Solid(LHUI.Stretch(LHUI.Node("Shade", root)), new Color(0.02f, 0.03f, 0.05f, 0f), true);
        Color accent = won ? LHUI.Green : LHUI.Red;

        var card = LHUI.At(LHUI.Node("Card", root), new Vector2(0f, -8f), new Vector2(960f, 990f));
        LHUI.Panel9(LHUI.Stretch(LHUI.Node("Fill", card)), new Color(0.063f, 0.078f, 0.118f, 1f), true);
        var outline = LHUI.Stretch(LHUI.Node("Outline", card));
        outline.offsetMin = new Vector2(-4f, -4f);
        outline.offsetMax = new Vector2(4f, 4f);
        var oimg = outline.gameObject.AddComponent<Image>();
        oimg.sprite = k.roundOutline;
        oimg.type = Image.Type.Sliced;
        oimg.pixelsPerUnitMultiplier = 1.1f;
        oimg.color = accent;
        oimg.raycastTarget = false;

        LHUI.Text(LHUI.TopMid(LHUI.Node("Title", card), new Vector2(0f, -112f), new Vector2(920f, 150f)), won ? "YOU ESCAPED!" : "HERO DOWN", 124f, accent);

        RectTransform chip = null;
        if (newBest)
        {
            chip = LHUI.Place(LHUI.Node("New Best", card), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-150f, 8f), new Vector2(330f, 66f));
            LHUI.Panel9(chip, LHUI.Gold);
            var sh = chip.gameObject.AddComponent<Shadow>();
            sh.effectColor = LHUI.GoldDark;
            sh.effectDistance = new Vector2(0f, -6f);
            LHUI.Text(LHUI.Stretch(LHUI.Node("Text", chip)), "NEW BEST TIME!", 38f, LHUI.Ink, TextAlignmentOptions.Center, LHUI.Style.Plain);
            chip.localRotation = Quaternion.Euler(0f, 0f, 6f);
            chip.localScale = Vector3.zero;
        }

        // time
        LHUI.Img(LHUI.TopMid(LHUI.Node("Clock", card), new Vector2(-196f, -262f), new Vector2(78f, 78f)), k.clock, new Color(1f, 1f, 1f, 0.78f));
        var timeText = LHUI.Text(LHUI.Place(LHUI.Node("Time", card), new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), new Vector2(-136f, -258f), new Vector2(420f, 150f)),
                                 "00:00", 136f, Color.white, TextAlignmentOptions.Left);

        string compare;
        if (won)
        {
            if (oldBest <= 0f) compare = "your first escape!";
            else if (newBest) compare = Seconds(Mathf.Max(1, Mathf.RoundToInt(oldBest - game.PlayTime))) + " faster than your best (" + LHUI.Clock(oldBest) + ")";
            else compare = Seconds(Mathf.Max(0, Mathf.RoundToInt(game.PlayTime - oldBest))) + " slower than your best (" + LHUI.Clock(oldBest) + ")";
        }
        else compare = game.Items >= game.MaxItems ? "so close - the gate was open!" : "power cells found: " + game.Items + " / " + game.MaxItems;
        var cmp = LHUI.Text(LHUI.TopMid(LHUI.Node("Compare", card), new Vector2(0f, -364f), new Vector2(920f, 50f)), compare, 40f, won ? LHUI.Green : Color.white, TextAlignmentOptions.Center, LHUI.Style.Thin);
        cmp.alpha = 0f;

        // stars (win) or a tip (lose)
        var stars = new RectTransform[3];
        if (won)
        {
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 228f;
                var s = LHUI.TopMid(LHUI.Node("Star " + (i + 1), card), new Vector2(x, -494f), new Vector2(158f, 158f));
                var img = LHUI.Img(s, k.star, earned[i] ? LHUI.Gold : new Color(1f, 1f, 1f, 0.14f));
                var sh = s.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.4f);
                sh.effectDistance = new Vector2(0f, -6f);
                s.localRotation = Quaternion.Euler(0f, 0f, (1 - i) * 10f);
                LHUI.Text(LHUI.TopMid(LHUI.Node("Goal " + (i + 1), card), new Vector2(x, -604f), new Vector2(228f, 40f)), goals[i], 30f,
                          earned[i] ? LHUI.Gold : LHUI.Dim, TextAlignmentOptions.Center, LHUI.Style.Thin);
                s.localScale = Vector3.zero;
                stars[i] = s;
            }
        }
        else
        {
            string[] tips =
            {
                "TIP: hold SHIFT to sprint between cover",
                "TIP: repair kits give health back",
                "TIP: drones hear your shots - pick your moment",
                "TIP: follow the green beams to find the cells"
            };
            var tip = LHUI.TopMid(LHUI.Node("Tip", card), new Vector2(0f, -540f), new Vector2(800f, 120f));
            LHUI.Panel9(tip, new Color(1f, 1f, 1f, 0.06f));
            LHUI.Text(LHUI.Stretch(LHUI.Node("Text", tip)), tips[Random.Range(0, tips.Length)], 36f, Color.white, TextAlignmentOptions.Center, LHUI.Style.Thin);
            stars[0] = tip;
            tip.localScale = Vector3.zero;
        }

        // stat tiles
        string acc = GameBehavior.ShotsFired > 0 ? Mathf.RoundToInt(100f * GameBehavior.ShotsHit / GameBehavior.ShotsFired) + "%" : "-";
        string[] labels = { "TIME", "CELLS", "DRONES", "HEALTH", "ACCURACY" };
        string[] values = { LHUI.Clock(game.PlayTime), game.Items + " / " + game.MaxItems,
                            game.EnemiesDefeated + " / " + Mathf.Max(game.EnemiesTotal, game.EnemiesDefeated),
                            game.HP + " / " + game.MaxHP, acc };
        var tiles = new RectTransform[labels.Length];
        for (int i = 0; i < labels.Length; i++)
        {
            var tile = LHUI.TopMid(LHUI.Node("Tile " + labels[i], card), new Vector2((i - 2) * 176f, -722f), new Vector2(162f, 136f));
            LHUI.Panel9(tile, new Color(1f, 1f, 1f, 0.07f));
            LHUI.Text(LHUI.TopMid(LHUI.Node("Label", tile), new Vector2(0f, -32f), new Vector2(160f, 36f)), labels[i], 27f, LHUI.Dim, TextAlignmentOptions.Center, LHUI.Style.Thin);
            LHUI.Text(LHUI.TopMid(LHUI.Node("Value", tile), new Vector2(0f, -88f), new Vector2(160f, 60f)), values[i], 46f, Color.white);
            tile.localScale = Vector3.zero;
            tiles[i] = tile;
        }

        // buttons
        var again = LHUI.Button(card, won ? "PLAY AGAIN" : "TRY AGAIN", new Vector2(492f, 104f), 52f, LHUI.ButtonStyle.Gold, () => hud.Restart());
        LHUI.TopMid((RectTransform)again.transform, new Vector2(-226f, -878f), new Vector2(492f, 104f));
        var menu = LHUI.Button(card, "MENU", new Vector2(348f, 104f), 52f, LHUI.ButtonStyle.Glass, ToMenu);
        LHUI.TopMid((RectTransform)menu.transform, new Vector2(258f, -878f), new Vector2(348f, 104f));
        LHUI.Text(LHUI.TopMid(LHUI.Node("Keys", card), new Vector2(0f, -950f), new Vector2(900f, 34f)),
                  "<color=#FFFFFF>R</color> / <color=#FFFFFF>ENTER</color>  play again        <color=#FFFFFF>ESC</color>  menu", 26f, LHUI.Dim, TextAlignmentOptions.Center, LHUI.Style.Thin);
        var buttons = new[] { (RectTransform)again.transform, (RectTransform)menu.transform };
        foreach (var b in buttons) b.localScale = Vector3.zero;

        LHAudio.Play("ui_hover", 1f, 0f, 0.8f);

        // timeline (real time - the game is frozen)
        float total = game.PlayTime;
        float countDur = Mathf.Clamp(0.4f + total / 120f, 0.5f, 1.1f);
        float countStart = 0.35f, countEnd = countStart + countDur;
        float starsT = countEnd + 0.15f;
        float tilesT = starsT + (won ? 0.75f : 0.25f);
        float buttonsT = tilesT + 0.5f;
        float end = buttonsT + 0.4f;
        int lastSec = -1, starTicks = 0, tileTicks = 0;
        float t = 0f;
        while (t < end)
        {
            t += Time.unscaledDeltaTime;
            if (t > 0.3f && (Input.anyKeyDown || Input.GetMouseButtonDown(0))) t = end;

            shade.color = new Color(0.02f, 0.03f, 0.05f, 0.78f * Mathf.Clamp01(t / 0.3f));
            card.localScale = Vector3.one * Mathf.LerpUnclamped(0.7f, 1f, LHUI.BackOut(t / 0.45f));
            if (chip != null) chip.localScale = Vector3.one * (t < countEnd ? 0f : LHUI.BackOut((t - countEnd) / 0.35f));

            float shown = total * Mathf.Clamp01((t - countStart) / countDur);
            timeText.text = LHUI.Clock(shown);
            int sec = Mathf.FloorToInt(shown);
            if (sec != lastSec && t < end) { lastSec = sec; if (sec % 3 == 0) LHAudio.Play("ui_hover", 0.5f, 0f, 1.3f); }
            cmp.alpha = Mathf.Clamp01((t - countEnd) / 0.3f);

            for (int i = 0; i < stars.Length; i++)
            {
                if (stars[i] == null) continue;
                float lt = (t - starsT - i * 0.22f) / 0.3f;
                stars[i].localScale = Vector3.one * (lt <= 0f ? 0f : (won ? Mathf.Lerp(1.8f, 1f, LHUI.EaseOut(lt)) * Mathf.Clamp01(lt * 3f) : LHUI.BackOut(lt)));
                if (lt > 0f && starTicks <= i && won)
                {
                    starTicks = i + 1;
                    if (t < end) LHAudio.Play(earned[i] ? "pickup" : "ui_click", earned[i] ? 0.9f : 0.5f, 0f, 1f + i * 0.12f);
                }
            }
            for (int i = 0; i < tiles.Length; i++)
            {
                float lt = (t - tilesT - i * 0.07f) / 0.3f;
                tiles[i].localScale = Vector3.one * (lt <= 0f ? 0f : LHUI.BackOut(lt));
                if (lt > 0f && tileTicks <= i) { tileTicks = i + 1; if (t < end) LHAudio.Play("ui_hover", 0.6f, 0f, 1.1f + i * 0.06f); }
            }
            for (int i = 0; i < buttons.Length; i++)
            {
                float lt = (t - buttonsT - i * 0.06f) / 0.3f;
                buttons[i].localScale = Vector3.one * (lt <= 0f ? 0f : LHUI.BackOut(lt));
            }
            yield return null;
        }

        shade.color = new Color(0.02f, 0.03f, 0.05f, 0.78f);
        card.localScale = Vector3.one;
        if (chip != null) chip.localScale = Vector3.one;
        timeText.text = LHUI.Clock(total);
        cmp.alpha = 1f;
        foreach (var s in stars) if (s != null) s.localScale = Vector3.one;
        foreach (var tile in tiles) tile.localScale = Vector3.one;
        foreach (var b in buttons) b.localScale = Vector3.one;
    }

    // =================================================================== update

    private void Update()
    {
        if (game == null || phase == Phase.Starting) return;
        float now = Time.unscaledTime;

        if (phase == Phase.Menu)
        {
            if (game.Started) StartCoroutine(Countdown());   // PLAY button, or ENTER / SPACE (handled by LHHud)
            else if (settings.IsOpen && Input.GetKeyDown(KeyCode.Escape)) settings.Close();
            return;
        }

        if (phase == Phase.Ended)
        {
            if (now - endTime > 0.8f)
            {
                if (Input.GetKeyDown(KeyCode.R)) hud.Restart();
                else if (Input.GetKeyDown(KeyCode.Escape)) ToMenu();
            }
            UpdateFeed(false);
            return;
        }

        bool paused = phase == Phase.Play && game.Started && !game.IsOver && Cursor.lockState != CursorLockMode.Locked;

        // pause follows the mouse lock (ESC frees the mouse = pause), exactly like the game already does
        if (resumeRequested && (!paused || Input.GetKeyDown(KeyCode.Escape))) resumeRequested = false;
        bool wantMenu = paused && !resumeRequested;
        if (wantMenu && !pauseShown) ShowPause();
        else if (!wantMenu && pauseShown) HidePause();
        if (pauseShown && settings.IsOpen && Input.GetKeyDown(KeyCode.Escape)) settings.Close();

        bool showPrompt = resumeRequested && paused && now - resumeTime > 0.5f;
        promptGroup.alpha = Mathf.MoveTowards(promptGroup.alpha, showPrompt ? 1f : 0f, Time.unscaledDeltaTime * 5f);

        bool live = phase == Phase.Play && !paused;
        bool low = live && game.HP > 0 && game.HP <= 3;
        lowGroup.alpha = low ? 0.75f + 0.25f * Mathf.Sin(now * 6f) : Mathf.MoveTowards(lowGroup.alpha, 0f, Time.unscaledDeltaTime * 4f);

        float ak = now - alarmTime;
        alarmGroup.alpha = live ? (ak < 0.15f ? ak / 0.15f : (ak < 2.4f ? 1f : Mathf.Max(0f, 1f - (ak - 2.4f) / 0.4f))) : 0f;
        alarm.localScale = Vector3.one * (ak < 0.3f ? Mathf.Lerp(1.25f, 1f, ak / 0.3f) : 1f);

        UpdateFeed(live);
        if (bestPill.gameObject.activeSelf) LHUI.Group(bestPill).alpha = live ? 1f : 0f;

#if UNITY_EDITOR
        // test keys (editor only): F6 = alarm banner, F7 = feed + repair, F8 = lose 3 health, F9 = win now, F10 = lose now
        if (phase == Phase.Play && !paused)
        {
            if (Input.GetKeyDown(KeyCode.F6)) OnMessage("ALARM! test");
            if (Input.GetKeyDown(KeyCode.F7)) { AddFeed("DRONE DOWN", "+1", k.drone, LHUI.DroneRed); game.Heal(1); }
            if (Input.GetKeyDown(KeyCode.F8)) game.HP = Mathf.Max(1, game.HP - 3);
            if (Input.GetKeyDown(KeyCode.F9)) { game.Items = game.MaxItems; game.ReachedExit(); }
            if (Input.GetKeyDown(KeyCode.F10)) game.HP = 0;
        }
#endif
    }

    private void LateUpdate()
    {
        TidyMarkers();
    }

    // markers that end up on the same spot (two cells in the same direction) are pushed apart
    private readonly List<RectTransform> markerList = new List<RectTransform>();

    private void TidyMarkers()
    {
        if (hud == null || hud.MarkerTemplate == null) return;
        Transform parent = hud.MarkerTemplate.parent;
        markerList.Clear();
        for (int i = 0; i < parent.childCount; i++)
        {
            var rt = parent.GetChild(i) as RectTransform;
            if (rt != null && rt != hud.MarkerTemplate && rt.gameObject.activeSelf) markerList.Add(rt);
        }
        if (markerList.Count < 2) return;
        const float minGap = 78f;
        for (int pass = 0; pass < 3; pass++)
            for (int a = 0; a < markerList.Count; a++)
                for (int b = a + 1; b < markerList.Count; b++)
                {
                    Vector2 pa = markerList[a].anchoredPosition, pb = markerList[b].anchoredPosition;
                    Vector2 d = pb - pa;
                    float dist = d.magnitude;
                    if (dist >= minGap) continue;
                    Vector2 dir = dist > 0.01f ? d / dist : Vector2.down;
                    // keep markers on the screen edge sliding along it
                    if (Mathf.Abs(dir.x) > Mathf.Abs(dir.y) && (pa.x < 120f || pb.x < 120f)) dir = new Vector2(0f, dir.y >= 0f ? 1f : -1f);
                    float push = (minGap - dist) * 0.5f;
                    markerList[a].anchoredPosition = pa - dir * push;
                    markerList[b].anchoredPosition = pb + dir * push;
                }
    }
}
