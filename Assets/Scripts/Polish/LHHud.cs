using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// POLISH: the new in-game UI. Health bar, power cells, objective, drones / time, crosshair with
/// hit marker, item and gate markers, pickup toasts, red damage vignette, and the title, pause,
/// win and lose screens. Built by Tools > Polish > 3 - Build New UI.
/// </summary>
public class LHHud : MonoBehaviour
{
    public GameBehavior Game;
    public MyPlayerBehaviour Player;

    [Header("Status (top left)")]
    public RectTransform StatusPanel;
    public RectTransform HeartIcon;
    public Image[] HealthSegments;
    public TMP_Text HealthValue;
    public Image[] CellIcons;
    public Sprite CellOn, CellOff;

    [Header("Top")]
    public TMP_Text Objective;
    public RectTransform ObjectivePill;
    public TMP_Text MessageLine;
    public TMP_Text DronesValue;
    public TMP_Text TimeValue;

    [Header("Centre")]
    public RectTransform[] CrossBars;     // up, down, left, right
    public Image[] CrossImages;
    public RectTransform HitMarker;
    public CanvasGroup Toast;
    public TMP_Text ToastTitle, ToastSub;

    [Header("Feedback")]
    public Image Vignette;
    public CanvasGroup ControlsHint;

    [Header("Markers")]
    public RectTransform MarkerTemplate;
    public Sprite DiamondSprite, ArrowSprite;

    [Header("Screens")]
    public Button GraphicsButton;
    public TMP_Text GraphicsLabel;
    public CanvasGroup Intro;
    public Button StartButton;
    public CanvasGroup Pause;
    public CanvasGroup End;
    public RectTransform EndCard;
    public Image EndCardOutline;
    public TMP_Text EndTitle, EndSub;
    public TMP_Text[] EndStatValues;     // time, cells, drones, health
    public Image[] EndStars;
    public Button EndButton;
    public TMP_Text EndButtonText;
    public Image EndButtonImage;

    public static bool SkipIntroNextLoad;

    static readonly Color Green = new Color(0.49f, 0.94f, 0.42f);
    static readonly Color Red = new Color(1f, 0.33f, 0.33f);
    static readonly Color Gold = new Color(1f, 0.82f, 0.36f);
    static readonly Color Empty = new Color(0.24f, 0.26f, 0.3f);

    private class Marker
    {
        public Transform target;
        public RectTransform rt;
        public Image icon;
        public TMP_Text label;
        public Color color;
        public float yOffset;
        public bool isGate;
    }

    private readonly List<Marker> _markers = new List<Marker>();
    private float _shownHp;
    private float _damageFlash, _healFlash;
    private float _statusShake;
    private float _toastTime = -10f;
    private float _messageTime = -10f;
    private float _hitTime = -10f;
    private int _lastShotsHit;
    private float _cellPopTime = -10f;
    private int _cellPopIndex = -1;
    private float _dronePopTime = -10f;
    private float _heartbeat;
    private float _endTime = -10f;
    private bool _intro, _ended;
    private Vector2 _statusBase;
    private Color _crossColor = Color.white;

    void Awake()
    {
        LHGraphicsQuality.ApplySaved();
        if (Game == null) Game = FindObjectOfType<GameBehavior>();
        if (Player == null) Player = FindObjectOfType<MyPlayerBehaviour>();
    }

    void OnEnable()
    {
        if (Game == null) return;
        Game.ItemsChanged += OnItems;
        Game.HPChanged += OnHp;
        Game.Message += OnMessage;
        Game.GameEnded += OnEnded;
        Game.EnemiesChanged += OnEnemies;
    }

    void OnDisable()
    {
        if (Game == null) return;
        Game.ItemsChanged -= OnItems;
        Game.HPChanged -= OnHp;
        Game.Message -= OnMessage;
        Game.GameEnded -= OnEnded;
        Game.EnemiesChanged -= OnEnemies;
    }

    void Start()
    {
        _shownHp = Game != null ? Game.HP : 10;
        if (StatusPanel != null) _statusBase = StatusPanel.anchoredPosition;
        if (Toast != null) Toast.alpha = 0f;
        if (HitMarker != null) HitMarker.gameObject.SetActive(false);
        if (Vignette != null) Vignette.color = new Color(1f, 0f, 0f, 0f);
        if (End != null) { End.alpha = 0f; End.gameObject.SetActive(false); }
        if (Pause != null) { Pause.alpha = 0f; Pause.gameObject.SetActive(false); }
        if (MessageLine != null) MessageLine.alpha = 0f;
        if (StartButton != null) StartButton.onClick.AddListener(StartGame);
        if (EndButton != null) EndButton.onClick.AddListener(Restart);
        if (GraphicsButton != null) GraphicsButton.onClick.AddListener(ToggleGraphics);
        UpdateGraphicsLabel();
        _lastShotsHit = GameBehavior.ShotsHit;
        OnItems(Game != null ? Game.Items : 0, Game != null ? Game.MaxItems : 4);
        OnEnemies();
        BuildMarkers();

        if (SkipIntroNextLoad || Intro == null)
        {
            SkipIntroNextLoad = false;
            if (Intro != null) Intro.gameObject.SetActive(false);
            if (Game != null) Game.SetStarted(true);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else
        {
            _intro = true;
            Intro.gameObject.SetActive(true);
            Intro.alpha = 1f;
            if (Game != null) Game.SetStarted(false);
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    public void StartGame()
    {
        if (!_intro) return;
        _intro = false;
        LHAudio.Play("ui_click", 1f, 0f);
        if (Game != null) Game.SetStarted(true);
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        ShowToast("FIND THE POWER CELLS!", "Follow the green beams of light", Green);
    }

    public void ToggleGraphics()
    {
        LHAudio.Play("ui_click", 1f, 0f);
        LHGraphicsQuality.Toggle();
        UpdateGraphicsLabel();
    }

    private void UpdateGraphicsLabel()
    {
        if (GraphicsLabel != null) GraphicsLabel.text = "GRAPHICS:  " + (LHGraphicsQuality.IsHigh ? "<color=#7CF06A>HIGH</color>" : "<color=#FFD15C>LOW</color>");
    }

    public void Restart()
    {
        LHAudio.Play("ui_click", 1f, 0f);
        SkipIntroNextLoad = true;
        if (Game != null) Game.RestartScene();
    }

    // ------------------------------------------------------------------ events

    private void OnItems(int n, int max)
    {
        if (CellIcons != null)
            for (int i = 0; i < CellIcons.Length; i++)
            {
                if (CellIcons[i] == null) continue;
                CellIcons[i].gameObject.SetActive(i < max);
                CellIcons[i].sprite = i < n ? CellOn : CellOff;
            }
        if (n > 0 && Time.timeSinceLevelLoad > 0.1f)
        {
            _cellPopIndex = n - 1;
            _cellPopTime = Time.unscaledTime;
            if (n >= max)
            {
                if (Game != null && Game.ExitGate != null)
                {
                    ShowToast("ALL POWER CELLS FOUND!", "The gate is open - get to the exit!", Gold);
                    AddGateMarker();
                }
            }
            else ShowToast("+1 POWER CELL", (max - n) + (max - n == 1 ? " more to go!" : " more to go!"), Green);
        }
        if (Objective != null)
        {
            bool gate = Game != null && Game.ExitGate != null;
            Objective.text = n >= max
                ? (gate ? "Get to the EXIT GATE!" : "All power cells found!")
                : (gate ? "Find the power cells to unlock the gate  " : "Find all the power cells  ") + "<color=#7CF06A>" + n + "/" + max + "</color>";
        }
    }

    private void OnHp(int hp, int change)
    {
        if (change < 0)
        {
            _damageFlash = 1f;
            _statusShake = 1f;
        }
        else if (change > 0) _healFlash = 1f;
    }

    private void OnMessage(string text)
    {
        // pickups and the gate have their own big toast; show everything else as a short line
        if (text.StartsWith("Item found") || text.StartsWith("All power cells") || text.StartsWith("You've found")) return;
        if (MessageLine == null) return;
        MessageLine.text = text;
        _messageTime = Time.unscaledTime;
    }

    private void OnEnemies()
    {
        if (Game == null || DronesValue == null) return;
        int total = Mathf.Max(Game.EnemiesTotal, Game.EnemiesDefeated);
        DronesValue.text = total >= 10 ? Game.EnemiesDefeated + "/" + total : Game.EnemiesDefeated + " / " + total;
        if (Game.EnemiesDefeated > 0) _dronePopTime = Time.unscaledTime;
    }

    private void OnEnded(bool won)
    {
        _ended = true;
        _endTime = Time.unscaledTime;
        if (End == null) return;
        End.gameObject.SetActive(true);
        End.alpha = 0f;
        Color c = won ? Green : Red;
        if (EndTitle != null) { EndTitle.text = won ? "YOU ESCAPED!" : "HERO DOWN"; EndTitle.color = c; }
        if (EndSub != null) EndSub.text = won ? "The gate is open and you made it out." : "The drones got you this time.";
        if (EndCardOutline != null) EndCardOutline.color = c;
        if (EndStatValues != null && EndStatValues.Length >= 4 && Game != null)
        {
            EndStatValues[0].text = FormatTime(Game.PlayTime);
            EndStatValues[1].text = Game.Items + " / " + Game.MaxItems;
            EndStatValues[2].text = Game.EnemiesDefeated + " / " + Mathf.Max(Game.EnemiesTotal, Game.EnemiesDefeated);
            EndStatValues[3].text = Game.HP + " / " + Game.MaxHP;
        }
        if (EndStars != null)
        {
            bool[] earned = { won, Game != null && Game.HP * 2 >= Game.MaxHP, Game != null && Game.EnemiesDefeated >= 3 };
            LHChallenge ch = LHChallenge.Active ? LHChallenge.Current : null;
            if (ch != null && Game != null)
            {
                // challenge mode: stars for escaping, beating the par time and destroying drones
                earned = new[] { won, won && Game.PlayTime <= ch.ParTime, Game.EnemiesDefeated >= ch.StarDrones };
                if (won && EndSub != null)
                {
                    EndSub.enableAutoSizing = true;
                    EndSub.fontSizeMin = 18f;
                    EndSub.fontSizeMax = 33f;
                    EndSub.text = StarGoal(earned[0], "Escaped") + "   \u00b7   " + StarGoal(earned[1], "Under " + FormatTime(ch.ParTime))
                                  + "   \u00b7   " + StarGoal(earned[2], ch.StarDrones + "+ drones down");
                }
            }
            for (int i = 0; i < EndStars.Length; i++)
            {
                if (EndStars[i] == null) continue;
                EndStars[i].gameObject.SetActive(won);
                EndStars[i].color = earned[Mathf.Min(i, 2)] ? Gold : new Color(1f, 1f, 1f, 0.15f);
            }
        }
        if (EndButtonText != null) EndButtonText.text = won ? "PLAY AGAIN" : "TRY AGAIN";
        if (EndButtonImage != null) EndButtonImage.color = won ? Gold : new Color(1f, 0.55f, 0.43f);
        if (Pause != null) Pause.gameObject.SetActive(false);
    }

    private static string StarGoal(bool earned, string text)
    {
        return earned ? "<color=#FFD15C>" + text + "</color>" : "<color=#FFFFFF59>" + text + "</color>";
    }

    public void ShowToast(string title, string sub, Color color)
    {
        if (Toast == null) return;
        ToastTitle.text = title;
        ToastTitle.color = color;
        ToastSub.text = sub;
        _toastTime = Time.unscaledTime;
    }

    // ------------------------------------------------------------------ markers

    private void BuildMarkers()
    {
        if (MarkerTemplate == null) return;
        MarkerTemplate.gameObject.SetActive(false);
        foreach (var item in FindObjectsOfType<ItemBehavior>())
            AddMarker(item.transform, Green, 1.4f, false);
    }

    private void AddGateMarker()
    {
        if (Game == null || Game.ExitGate == null) return;
        AddMarker(Game.ExitGate.transform, Gold, 6f, true);
    }

    private void AddMarker(Transform target, Color c, float yOffset, bool gate)
    {
        RectTransform rt = Instantiate(MarkerTemplate, MarkerTemplate.parent);
        rt.gameObject.SetActive(true);
        var m = new Marker
        {
            target = target, rt = rt, icon = rt.GetComponent<Image>(), label = rt.GetComponentInChildren<TMP_Text>(),
            color = c, yOffset = yOffset, isGate = gate
        };
        if (m.icon != null) m.icon.color = c;
        _markers.Add(m);
    }

    private void UpdateMarkers()
    {
        Camera cam = Camera.main;
        var canvasRt = (RectTransform)transform;
        Vector2 size = canvasRt.rect.size;
        bool show = !_intro && !_ended;
        foreach (var m in _markers)
        {
            if (m.target == null || !m.target.gameObject.activeInHierarchy || !show || cam == null)
            {
                if (m.rt.gameObject.activeSelf) m.rt.gameObject.SetActive(false);
                continue;
            }
            Vector3 wp = m.target.position + Vector3.up * m.yOffset;
            float dist = Player != null ? Vector3.Distance(Player.transform.position, m.target.position) : 0f;
            if (dist < 3.5f) { if (m.rt.gameObject.activeSelf) m.rt.gameObject.SetActive(false); continue; }
            if (!m.rt.gameObject.activeSelf) m.rt.gameObject.SetActive(true);

            Vector3 local = cam.transform.InverseTransformPoint(wp);
            Vector3 vp = cam.WorldToViewportPoint(wp);
            const float margin = 0.05f;
            bool off = local.z <= 0f || vp.x < margin || vp.x > 1f - margin || vp.y < margin || vp.y > 1f - margin;
            Vector2 pos;
            if (!off)
            {
                pos = new Vector2(vp.x, vp.y);
                m.icon.sprite = DiamondSprite;
                m.rt.localRotation = Quaternion.identity;
            }
            else
            {
                Vector2 dir = new Vector2(local.x, local.y);
                if (local.z <= 0f && dir.sqrMagnitude < 0.01f) dir = Vector2.down;
                dir.Normalize();
                float k = Mathf.Min((0.5f - margin) / Mathf.Max(Mathf.Abs(dir.x), 1e-4f), (0.5f - margin) / Mathf.Max(Mathf.Abs(dir.y), 1e-4f));
                pos = new Vector2(0.5f, 0.5f) + dir * k;
                m.icon.sprite = ArrowSprite;
                m.rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
            }
            m.rt.anchoredPosition = new Vector2(pos.x * size.x, pos.y * size.y);
            float pulse = m.isGate ? 1f + 0.12f * Mathf.Sin(Time.unscaledTime * 6f) : 1f;
            m.rt.localScale = Vector3.one * pulse * Mathf.Lerp(1.1f, 0.75f, Mathf.InverseLerp(10f, 120f, dist));
            if (m.label != null)
            {
                m.label.text = Mathf.RoundToInt(dist) + " m";
                m.label.rectTransform.rotation = Quaternion.identity;
            }
        }
    }

    // ------------------------------------------------------------------ every frame

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float t = Time.unscaledTime;

        // pause when the mouse is freed (Esc) during play
        bool playing = Game != null && Game.Started && !Game.IsOver;
        bool paused = playing && Cursor.lockState != CursorLockMode.Locked;
        if (playing) Time.timeScale = paused ? 0f : 1f;
        Fade(Pause, paused, dt * 8f);

        // intro fades out after Start
        if (Intro != null && !_intro && Intro.gameObject.activeSelf)
        {
            Intro.alpha = Mathf.MoveTowards(Intro.alpha, 0f, dt * 4f);
            if (Intro.alpha <= 0f) Intro.gameObject.SetActive(false);
        }
        if (_intro)
        {
            // keep the mouse free on the title screen (other scripts lock it when they start)
            if (Cursor.lockState != CursorLockMode.None) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) StartGame();
        }

        if (Game == null) return;

        // health bar: lost segments flash white, then empty
        int hp = Game.HP;
        _shownHp = Mathf.MoveTowards(_shownHp, hp, dt * (hp < _shownHp ? 4f : 8f));
        if (HealthSegments != null)
        {
            Color fillCol = hp <= 3 ? Color.Lerp(Red, Color.white, 0.25f + 0.25f * Mathf.Sin(t * 8f)) : Green;
            for (int i = 0; i < HealthSegments.Length; i++)
            {
                if (HealthSegments[i] == null) continue;
                Color c = i < hp ? fillCol : (i < Mathf.CeilToInt(_shownHp) ? Color.white : Empty);
                if (_healFlash > 0f && i < hp) c = Color.Lerp(c, Color.white, _healFlash);
                HealthSegments[i].color = c;
            }
        }
        if (HealthValue != null) { HealthValue.text = hp + " / " + Game.MaxHP; HealthValue.color = hp <= 3 ? Red : Color.white; }
        if (HeartIcon != null)
        {
            float beat = hp <= 3 ? 1f + 0.15f * Mathf.Max(0f, Mathf.Sin(t * 9f)) : 1f + 0.05f * Mathf.Max(0f, Mathf.Sin(t * 3f));
            HeartIcon.localScale = Vector3.one * (beat + _damageFlash * 0.3f);
        }
        if (StatusPanel != null)
        {
            _statusShake = Mathf.MoveTowards(_statusShake, 0f, dt * 3f);
            StatusPanel.anchoredPosition = _statusBase + new Vector2(Mathf.Sin(t * 70f), Mathf.Cos(t * 55f)) * 9f * _statusShake;
        }

        // red edges when hurt, and a slow pulse at low health
        _damageFlash = Mathf.MoveTowards(_damageFlash, 0f, dt * 1.7f);
        _healFlash = Mathf.MoveTowards(_healFlash, 0f, dt * 2f);
        float low = (hp <= 3 && playing) ? 0.22f + 0.12f * Mathf.Sin(t * 5f) : 0f;
        if (Vignette != null)
        {
            Color vc = _healFlash > _damageFlash ? new Color(0.4f, 1f, 0.4f, _healFlash * 0.45f) : new Color(0.85f, 0.05f, 0.05f, Mathf.Max(_damageFlash * 0.85f, low));
            Vignette.color = vc;
        }
        if (hp <= 3 && hp > 0 && playing && !paused)
        {
            _heartbeat -= dt;
            if (_heartbeat <= 0f) { _heartbeat = 1.1f; LHAudio.Play("heartbeat", 0.6f, 0f); }
        }

        // drones + time
        if (TimeValue != null) TimeValue.text = FormatTime(Game.PlayTime);
        if (DronesValue != null) DronesValue.transform.localScale = Vector3.one * (1f + Pop(t - _dronePopTime, 0.35f) * 0.5f);

        // cell icon pop
        if (CellIcons != null && _cellPopIndex >= 0 && _cellPopIndex < CellIcons.Length && CellIcons[_cellPopIndex] != null)
            CellIcons[_cellPopIndex].transform.localScale = Vector3.one * (1f + Pop(t - _cellPopTime, 0.4f) * 0.7f);

        // crosshair: opens up when shooting / sprinting, red over an enemy
        if (CrossBars != null && CrossBars.Length == 4 && Player != null)
        {
            float sinceShot = Time.time - Player.LastShotTime;
            float spread = 10f + Mathf.Clamp01(1f - sinceShot / 0.18f) * 9f + (Player.IsSprinting ? 8f : 0f) + (Player.IsOnGround ? 0f : 6f);
            CrossBars[0].anchoredPosition = new Vector2(0f, spread + 8f);
            CrossBars[1].anchoredPosition = new Vector2(0f, -spread - 8f);
            CrossBars[2].anchoredPosition = new Vector2(-spread - 8f, 0f);
            CrossBars[3].anchoredPosition = new Vector2(spread + 8f, 0f);
            Collider ac = CameraBehavior.AimCollider;
            bool onEnemy = ac != null && ac.GetComponentInParent<EnemyBehavior>() != null;
            _crossColor = Color.Lerp(_crossColor, onEnemy ? Red : Color.white, 1f - Mathf.Exp(-15f * dt));
            if (CrossImages != null) foreach (var im in CrossImages) if (im != null) im.color = _crossColor;
            bool showCross = playing && !paused;
            GameObject crossRoot = CrossBars[0].parent.gameObject;
            if (crossRoot.activeSelf != showCross) crossRoot.SetActive(showCross);
        }

        // hit marker
        if (GameBehavior.ShotsHit != _lastShotsHit)
        {
            _lastShotsHit = GameBehavior.ShotsHit;
            _hitTime = t;
            LHAudio.Play("ui_hover", 0.8f, 0f, 1.6f);
        }
        if (HitMarker != null)
        {
            float k = t - _hitTime;
            bool on = k < 0.18f;
            if (HitMarker.gameObject.activeSelf != on) HitMarker.gameObject.SetActive(on);
            if (on) HitMarker.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f, k / 0.18f);
        }

        // toast + message line
        if (Toast != null)
        {
            float k = t - _toastTime;
            Toast.alpha = k < 0.15f ? k / 0.15f : (k < 2.2f ? 1f : Mathf.Max(0f, 1f - (k - 2.2f) / 0.5f));
            Toast.transform.localScale = Vector3.one * (1f + Pop(k, 0.3f) * 0.35f);
        }
        if (MessageLine != null)
        {
            float k = t - _messageTime;
            MessageLine.alpha = k < 0.15f ? k / 0.15f : (k < 3f ? 1f : Mathf.Max(0f, 1f - (k - 3f) / 0.5f));
        }

        // controls hint disappears after a while
        if (ControlsHint != null) Fade(ControlsHint, playing && Game.PlayTime < 14f, dt * 2f);

        // end screen pops in (mouse stays free so the button can be clicked; Enter / Space also work)
        if (_ended && End != null)
        {
            if (Cursor.lockState != CursorLockMode.None) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            if (t - _endTime > 0.6f && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space))) Restart();
            float k = t - _endTime;
            End.alpha = Mathf.Clamp01(k / 0.25f);
            if (EndCard != null) EndCard.localScale = Vector3.one * BackOut(Mathf.Clamp01(k / 0.45f));
        }

        UpdateMarkers();
    }

    // ------------------------------------------------------------------ helpers

    private static void Fade(CanvasGroup g, bool show, float speed)
    {
        if (g == null) return;
        if (show && !g.gameObject.activeSelf) { g.gameObject.SetActive(true); g.alpha = 0f; }
        g.alpha = Mathf.MoveTowards(g.alpha, show ? 1f : 0f, speed);
        if (!show && g.alpha <= 0f && g.gameObject.activeSelf) g.gameObject.SetActive(false);
    }

    private static float Pop(float k, float len)
    {
        if (k < 0f || k > len) return 0f;
        return Mathf.Sin(k / len * Mathf.PI) * (1f - k / len);
    }

    private static float BackOut(float x)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }

    public static string FormatTime(float s)
    {
        int m = Mathf.FloorToInt(s / 60f);
        int sec = Mathf.FloorToInt(s % 60f);
        return m.ToString("00") + ":" + sec.ToString("00");
    }
}
