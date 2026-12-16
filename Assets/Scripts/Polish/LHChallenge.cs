using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// POLISH: Challenge mode - makes the core loop harder and more interesting:
///  1. Shrine guards: a drone patrols a tight ring around each power cell.
///  2. Alarm + difficulty ramp: taking a cell sends nearby drones hunting you, and every cell
///     makes all drones faster, quicker to attack and sharper-eyed.
///  3. Escape wave: when the gate opens, extra drones drop in between you and the exit.
///  4. Turret drones: a second drone type that keeps its distance and fires slow orbs.
///  5. Stars: escape / beat the par time / destroy enough drones.
/// Built by Tools > Polish > 4 - Build Challenge Mode. Switch with Tools > Polish > Use Classic / Challenge Gameplay.
/// When this object is turned off the game plays exactly like before.
/// </summary>
public class LHChallenge : MonoBehaviour
{
    public static LHChallenge Current { get; private set; }
    public static bool Active => Current != null && Current.isActiveAndEnabled;

    [Tooltip("Remembered by the Use Classic / Challenge Gameplay menu (also used by Use Old / New Look)")]
    public bool WantOn = true;

    [Header("1 - Shrine guards")]
    public float GuardRadius = 7f;
    public float GuardSightRange = 22f;
    [Tooltip("Only drones this close to a power cell can become its guard")]
    public float GuardSearchRange = 30f;

    [Header("2 - Alarm + difficulty ramp")]
    public float AlarmRadius = 45f;
    public float AlarmHuntTime = 8f;
    public float ChaseSpeedPerCell = 0.8f;
    public float CooldownPerCell = 0.9f;
    public float SightPerCell = 1.5f;

    [Header("3 - Escape wave")]
    public GameObject MeleeTemplate;
    public GameObject TurretTemplate;
    public Vector3[] EscapeSpawns;
    public bool[] EscapeSpawnIsTurret;
    public float EscapeDelay = 1.4f;
    [Tooltip("The escape drones guard the gate, and go after you once you are this close to it")]
    public float EscapeAggroRange = 40f;
    public Color SpawnColor = new Color(1f, 0.35f, 0.3f);

    [Header("4 - Turret drones")]
    public EnemyBehavior[] Turrets;
    public float TurretPostRadius = 4f;

    [Header("5 - Stars")]
    [Tooltip("Escape faster than this (seconds) for the time star")]
    public float ParTime = 210f;
    [Tooltip("Destroy at least this many drones for the drone star")]
    public int StarDrones = 6;

    public int Threat { get; private set; }

    private GameBehavior _game;
    private LHHud _hud;
    private readonly List<EnemyBehavior> _escapers = new List<EnemyBehavior>();
    private float _nextAggroCheck;

    void Awake()
    {
        Current = this;
    }

    void OnEnable()
    {
        Current = this;
        if (_game == null) _game = FindObjectOfType<GameBehavior>();
        if (_game != null) _game.ItemsChanged += OnItems;
    }

    void OnDisable()
    {
        if (_game != null) _game.ItemsChanged -= OnItems;
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    void Start()
    {
        _hud = FindObjectOfType<LHHud>();
        AssignGuards();
        if (Turrets != null)
            foreach (var t in Turrets)
                if (t != null) t.SetGuardPost(t.transform.position, TurretPostRadius, 4);
        UpdateIntroText();
    }

    void Update()
    {
        // the escape drones stay at the gate until you come close, then they all go for you
        if (_escapers.Count == 0 || Time.time < _nextAggroCheck || _game == null || _game.ExitGate == null) return;
        _nextAggroCheck = Time.time + 0.5f;
        if (Flat(PlayerPos(), _game.ExitGate.transform.position) > EscapeAggroRange) return;
        foreach (var e in _escapers) if (e != null) e.Hunt(1.5f);
    }

    // ------------------------------------------------------------------ 1 - guards

    private void AssignGuards()
    {
        var drones = new List<EnemyBehavior>();
        foreach (var e in FindObjectsOfType<EnemyBehavior>()) if (!e.Ranged) drones.Add(e);
        int assigned = 0;
        foreach (var cell in FindObjectsOfType<ItemBehavior>())
        {
            EnemyBehavior best = null;
            float bestD = GuardSearchRange;
            foreach (var d in drones)
            {
                float dist = Flat(d.transform.position, cell.transform.position);
                if (dist < bestD) { bestD = dist; best = d; }
            }
            if (best == null) continue;
            drones.Remove(best);
            best.SetGuardPost(cell.transform.position, GuardRadius);
            best.SightRange = Mathf.Max(best.SightRange, GuardSightRange);
            assigned++;
        }
        Debug.Log("[Polish] Challenge mode: " + assigned + " shrine guards, " + (Turrets != null ? Turrets.Length : 0) + " turret drones");
    }

    private void UpdateIntroText()
    {
        if (_hud == null || _hud.Intro == null) return;
        Transform line = _hud.Intro.transform.Find("Mission Card/Line 3");
        var text = line != null ? line.GetComponent<TMP_Text>() : null;
        if (text != null) text.text = "Each cell sets off an alarm - fight or run!";
    }

    // ------------------------------------------------------------------ 2 - alarm + ramp, 3 - escape

    private void OnItems(int n, int max)
    {
        if (n <= 0 || _game == null) return;
        Threat = n;
        var all = FindObjectsOfType<EnemyBehavior>();
        foreach (var e in all) e.SetThreat(Threat, ChaseSpeedPerCell, CooldownPerCell, SightPerCell);

        Vector3 p = PlayerPos();
        int woke = 0;
        foreach (var e in all)
        {
            if (e.CurrentState == EnemyBehavior.State.Dead) continue;
            if (Flat(e.transform.position, p) > AlarmRadius) continue;
            e.Hunt(AlarmHuntTime);
            woke++;
        }
        StartCoroutine(AlarmSound());

        if (n >= max) StartCoroutine(EscapeWave());
        else if (woke > 0) _game.ShowMessage("ALARM! " + woke + (woke == 1 ? " drone is" : " drones are") + " hunting you - threat level " + Threat + "/" + max);
        else _game.ShowMessage("ALARM! The drones are getting faster - threat level " + Threat + "/" + max);
    }

    private IEnumerator AlarmSound()
    {
        for (int i = 0; i < 2; i++)
        {
            LHAudio.Play("enemy_alert", 0.7f, 0f, 0.6f);
            yield return new WaitForSeconds(0.28f);
        }
    }

    private IEnumerator EscapeWave()
    {
        yield return new WaitForSeconds(EscapeDelay);
        if (_game == null || _game.IsOver || EscapeSpawns == null) yield break;
        int spawned = 0;
        for (int i = 0; i < EscapeSpawns.Length; i++)
        {
            bool turret = EscapeSpawnIsTurret != null && i < EscapeSpawnIsTurret.Length && EscapeSpawnIsTurret[i];
            GameObject tpl = turret ? TurretTemplate : MeleeTemplate;
            if (tpl == null) continue;
            if (!NavMesh.SamplePosition(EscapeSpawns[i], out NavMeshHit hit, 8f, NavMesh.AllAreas)) continue;
            StartCoroutine(SpawnDrone(tpl, hit.position, i * 0.35f, turret));
            spawned++;
        }
        if (spawned > 0)
        {
            _game.AddEnemies(spawned);
            _game.ShowMessage(spawned + " drones are guarding the exit - fight or run!");
        }
    }

    private IEnumerator SpawnDrone(GameObject tpl, Vector3 ground, float delay, bool turret)
    {
        yield return new WaitForSeconds(delay);
        Vector3 look = PlayerPos() - ground;
        look.y = 0f;
        Quaternion rot = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : Quaternion.identity;
        Vector3 top = ground + Vector3.up * 7f;
        GameObject d = Instantiate(tpl, top, rot, transform);
        d.name = turret ? "Escape Turret Drone" : "Escape Drone";
        var agent = d.GetComponent<NavMeshAgent>();
        if (agent != null) agent.enabled = false;
        d.SetActive(true);

        Color c = turret ? new Color(0.78f, 0.4f, 1f) : SpawnColor;
        LHFx.Ring(ground + Vector3.up * 0.1f, 6f, 0.7f, c);
        LHFx.Light(ground + Vector3.up * 2f, c, 6f, 14f, 0.7f);
        LHAudio.PlayAt("enemy_alert", ground, 1f, 0.05f, 70f);

        // drop in from the sky
        float t = 0f;
        const float fall = 0.6f;
        while (t < fall)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / fall);
            d.transform.position = Vector3.LerpUnclamped(top, ground, k * k);
            yield return null;
        }
        d.transform.position = ground;
        LHFx.Dust(ground, 3f);
        LHFx.Ring(ground + Vector3.up * 0.1f, 4f, 0.4f, Color.white);
        CameraBehavior.Shake(Mathf.Lerp(0.2f, 0.05f, Mathf.InverseLerp(8f, 40f, Flat(ground, PlayerPos()))));
        if (agent != null)
        {
            agent.enabled = true;
            agent.Warp(ground);
        }
        var e = d.GetComponent<EnemyBehavior>();
        if (e != null)
        {
            e.SetThreat(Threat, ChaseSpeedPerCell, CooldownPerCell, SightPerCell);
            yield return null;
            e.SetGuardPost(ground, 4f, 4);
            _escapers.Add(e);
        }
    }

    // ------------------------------------------------------------------ helpers

    private Vector3 PlayerPos()
    {
        GameObject p = GameObject.Find("Player");
        return p != null ? p.transform.position : transform.position;
    }

    private static float Flat(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        return Vector3.Distance(a, b);
    }
}
