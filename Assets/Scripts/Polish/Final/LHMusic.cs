using UnityEngine;

/// <summary>
/// FINAL UI (Lone Hero): two music layers that loop together. "Explore" plays all the time; "action"
/// (drums + bass) fades in while drones are chasing or hunting you, or when health is low.
/// Quieter on the menu, ducked while paused, fades out at the end (the win / lose sounds take over).
/// </summary>
public class LHMusic : MonoBehaviour
{
    public enum Mode { Menu, Play, End }
    public Mode mode = Mode.Menu;

    private AudioSource explore, action;
    private bool started;
    private float intensity, duck = 1f, duckTarget = 1f, nextScan;
    private int hunting;

    private void Start()
    {
        var k = LHFinal.Kit;
        explore = Make(k != null ? k.musicExplore : null);
        action = Make(k != null ? k.musicAction : null);
    }

    private AudioSource Make(AudioClip clip)
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.clip = clip;
        s.loop = true;
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.volume = 0f;
        s.priority = 0;
        return s;
    }

    public void Duck(float to) { duckTarget = Mathf.Clamp01(to); }

    private static bool Ready(AudioClip c)
    {
        if (c == null) return false;
        if (c.loadState == AudioDataLoadState.Loaded) return true;
        if (c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData();
        return false;
    }

    private void Update()
    {
        if (explore == null || action == null) return;
        if (!started)
        {
            // WebGL loads audio in the background: start both layers together once both are ready
            if (!Ready(explore.clip) || !Ready(action.clip)) return;
            explore.Play();
            action.Play();
            started = true;
        }

        float dt = Time.unscaledDeltaTime;
        var game = GameBehavior.Instance;
        float target = 0f;
        if (mode == Mode.Play && game != null)
        {
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 0.5f;
                hunting = 0;
                foreach (var e in FindObjectsOfType<EnemyBehavior>())
                    if (e.CurrentState != EnemyBehavior.State.Dead && (e.CurrentState == EnemyBehavior.State.Chase || e.IsHunting)) hunting++;
            }
            if (hunting > 0) target = 1f;
            if (game.HP <= 3) target = Mathf.Max(target, 0.6f);
        }
        intensity = Mathf.MoveTowards(intensity, target, dt * (target > intensity ? 0.8f : 0.22f));
        duck = Mathf.MoveTowards(duck, duckTarget, dt * 2f);

        float m = LHSettings.Music * duck;
        float exploreVol = mode == Mode.Menu ? 0.5f : (mode == Mode.Play ? 0.55f : 0f);
        float actionVol = mode == Mode.Play ? intensity * 0.7f : 0f;
        explore.volume = Mathf.MoveTowards(explore.volume, exploreVol * m, dt * (mode == Mode.End ? 0.6f : 0.9f));
        action.volume = Mathf.MoveTowards(action.volume, actionVol * m, dt * 0.9f);
    }
}
