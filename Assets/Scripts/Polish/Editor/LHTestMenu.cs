using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// POLISH (editor only, Play mode only): shortcuts for testing the polish quickly.
/// Tools > Polish > Test > ... (they do nothing outside Play mode and are not in builds).
/// </summary>
public static class LHTestMenu
{
    static MyPlayerBehaviour Player => Object.FindObjectOfType<MyPlayerBehaviour>();

    static void PlaceNear(Vector3 target, float distance, float height = 1.5f)
    {
        var p = Player;
        if (p == null) return;
        Vector3 dir = target - p.transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
        dir.Normalize();
        Vector3 pos = target - dir * distance;
        Terrain t = Terrain.activeTerrain;
        if (t != null) pos.y = t.SampleHeight(pos) + t.transform.position.y + height;
        var rb = p.GetComponent<Rigidbody>();
        if (rb != null) rb.velocity = Vector3.zero;
        p.transform.position = pos;
        float yaw = Quaternion.LookRotation(dir).eulerAngles.y;
        if (CameraBehavior.Instance != null) CameraBehavior.Instance.SnapTo(yaw, 6f);
    }

    static void PlaceAt(Vector3 pos, Vector3 lookAt)
    {
        var p = Player;
        if (p == null) return;
        Terrain t = Terrain.activeTerrain;
        if (t != null) pos.y = t.SampleHeight(pos) + t.transform.position.y + 1.5f;
        var rb = p.GetComponent<Rigidbody>();
        if (rb != null) rb.velocity = Vector3.zero;
        p.transform.position = pos;
        Vector3 d = lookAt - pos;
        float yaw = Quaternion.LookRotation(new Vector3(d.x, 0f, d.z).sqrMagnitude > 0.01f ? new Vector3(d.x, 0f, d.z) : Vector3.forward).eulerAngles.y;
        if (CameraBehavior.Instance != null) CameraBehavior.Instance.SnapTo(yaw - 4f, 6f);
    }

    [MenuItem("Tools/Polish/Test/Go to the nearest power cell _F6")]
    static void GoCell()
    {
        if (!Application.isPlaying) return;
        var p = Player;
        var item = Object.FindObjectsOfType<ItemBehavior>().OrderBy(i => Vector3.Distance(i.transform.position, p.transform.position)).FirstOrDefault();
        if (item != null) PlaceAt(item.transform.position + new Vector3(0f, 0f, -6f), item.transform.position);
    }

    [MenuItem("Tools/Polish/Test/Go to the nearest drone")]
    static void GoDrone()
    {
        if (!Application.isPlaying) return;
        var p = Player;
        var e = Object.FindObjectsOfType<EnemyBehavior>().OrderBy(i => Vector3.Distance(i.transform.position, p.transform.position)).FirstOrDefault();
        if (e == null) return;
        // stand in the open middle of its patrol area (shrines have no trees), looking at it
        Vector3 c = e.PatrolRoute != null ? e.PatrolRoute.position : e.transform.position;
        PlaceAt(c + new Vector3(0f, 0f, -4f), e.transform.position);
    }

    [MenuItem("Tools/Polish/Test/Go to the nearest turret drone _F8")]
    static void GoTurret()
    {
        if (!Application.isPlaying) return;
        var p = Player;
        // each press goes to the next turret drone
        var all = Object.FindObjectsOfType<EnemyBehavior>().Where(i => i.Ranged).OrderBy(i => i.name).ToArray();
        if (all.Length == 0) return;
        var e = all[(_turret++) % all.Length];
        // stand on the path 14 m from it, on the side of the nearest power cell, looking at it
        var cell = Object.FindObjectsOfType<ItemBehavior>().OrderBy(i => Vector3.Distance(i.transform.position, e.transform.position)).FirstOrDefault();
        Vector3 dir = cell != null ? cell.transform.position - e.transform.position : Vector3.back;
        dir.y = 0f;
        dir.Normalize();
        PlaceAt(e.transform.position + dir * 14f, e.transform.position);
    }

    [MenuItem("Tools/Polish/Test/Fire a test orb across the view _F5")]
    static void TestOrb()
    {
        if (!Application.isPlaying || Camera.main == null) return;
        Transform cam = Camera.main.transform;
        Vector3 target = cam.position + cam.forward * 9f;
        Vector3 from = target + cam.right * 9f + cam.forward * 3f;
        LHOrb.Spawn(from, (target - cam.right * 9f) - from, 9f, 0, new Color(0.78f, 0.4f, 1f), null);
    }

    [MenuItem("Tools/Polish/Test/Write drone report _F7")]
    static void DroneReport()
    {
        if (!Application.isPlaying) return;
        var gm = GameBehavior.Instance;
        var p = Player;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("time " + gm.PlayTime.ToString("F1") + "  hp " + gm.HP + "  cells " + gm.Items + "/" + gm.MaxItems
                      + "  drones down " + gm.EnemiesDefeated + "/" + gm.EnemiesTotal
                      + "  challenge " + LHChallenge.Active + "  threat " + (LHChallenge.Current != null ? LHChallenge.Current.Threat : 0)
                      + "  player " + (p != null ? p.transform.position.ToString("F0") : "-")
                      + "  orbs fired " + LHOrb.Fired + " hit " + LHOrb.Hits);
        foreach (var e in Object.FindObjectsOfType<EnemyBehavior>().OrderBy(i => i.name))
        {
            float d = p != null ? Vector3.Distance(e.transform.position, p.transform.position) : 0f;
            sb.AppendLine(e.name.PadRight(24) + " " + e.CurrentState.ToString().PadRight(7) + (e.Ranged ? " TURRET" : " melee ")
                          + " hunt=" + (e.IsHunting ? "Y" : "n") + " chase=" + e.ChaseSpeed.ToString("F1")
                          + " cd=" + e.AttackCooldown.ToString("F2") + "/" + e.RangedCooldown.ToString("F2")
                          + " sight=" + e.SightRange.ToString("F0") + " lives=" + e.EnemyLives
                          + " dist=" + d.ToString("F1") + " pos=" + e.transform.position.ToString("F0"));
        }
        System.IO.File.WriteAllText("Temp/LHDrones.txt", sb.ToString());
        Debug.Log("[Polish test] drone report written to Temp/LHDrones.txt\n" + sb);
    }

    [MenuItem("Tools/Polish/Test/Go to the exit gate")]
    static void GoGate()
    {
        if (!Application.isPlaying) return;
        var g = Object.FindObjectOfType<LHExitGate>();
        if (g != null) PlaceAt(g.transform.position + new Vector3(0f, 0f, -12f), g.transform.position);
    }

    [MenuItem("Tools/Polish/Test/Collect all but one cell")]
    static void CollectMost()
    {
        if (!Application.isPlaying) return;
        var gm = GameBehavior.Instance;
        var items = Object.FindObjectsOfType<ItemBehavior>();
        for (int i = 0; i < items.Length - 1; i++)
        {
            items[i].gameObject.SetActive(false);
            Object.Destroy(items[i].gameObject);
            gm.Items += 1;
        }
    }

    [MenuItem("Tools/Polish/Test/Hurt the player (2)")]
    static void Hurt()
    {
        if (!Application.isPlaying) return;
        var p = Player;
        GameBehavior.Instance.DamagePlayer(2, p.transform.position + p.transform.forward * 2f, 7f);
    }

    [MenuItem("Tools/Polish/Test/Shoot the nearest drone")]
    static void HitDrone()
    {
        if (!Application.isPlaying) return;
        var p = Player;
        var e = Object.FindObjectsOfType<EnemyBehavior>().OrderBy(i => Vector3.Distance(i.transform.position, p.transform.position)).FirstOrDefault();
        if (e != null) e.TakeHit(e.transform.position + Vector3.up * 0.3f, (e.transform.position - p.transform.position).normalized);
    }

    [MenuItem("Tools/Polish/Test/Look at the nearest drone")]
    static void FaceDrone()
    {
        if (!Application.isPlaying) return;
        var p = Player;
        var e = Object.FindObjectsOfType<EnemyBehavior>().OrderBy(i => Vector3.Distance(i.transform.position, p.transform.position)).FirstOrDefault();
        if (e == null || CameraBehavior.Instance == null) return;
        Vector3 d = e.transform.position - (p.transform.position + Vector3.up * 1f);
        float yaw = Quaternion.LookRotation(new Vector3(d.x, 0f, d.z)).eulerAngles.y;
        float pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
        CameraBehavior.Instance.SnapTo(yaw - 4f, pitch);
    }

    [MenuItem("Tools/Polish/Test/God mode on-off")]
    static void God()
    {
        GameBehavior.DebugGodMode = !GameBehavior.DebugGodMode;
        Debug.Log("[Polish test] God mode " + (GameBehavior.DebugGodMode ? "ON" : "OFF"));
    }

    [MenuItem("Tools/Polish/Test/Collect every cell")]
    static void CollectAll()
    {
        if (!Application.isPlaying) return;
        var gm = GameBehavior.Instance;
        foreach (var it in Object.FindObjectsOfType<ItemBehavior>())
        {
            if (it.gameObject.activeSelf == false) continue;
            it.gameObject.SetActive(false);
            Object.Destroy(it.gameObject);
            gm.Items += 1;
        }
    }

    [MenuItem("Tools/Polish/Test/Show all effects")]
    static void Showcase()
    {
        if (!Application.isPlaying) return;
        new GameObject("FX showcase").AddComponent<LHFxShowcase>();
    }

    static int _shot, _turret;

    [MenuItem("Tools/Polish/Test/Save screenshot _F9")]
    static void Screenshot()
    {
        System.IO.Directory.CreateDirectory("Temp/Shots");
        string path = "Temp/Shots/play_" + (++_shot) + ".png";
        ScreenCapture.CaptureScreenshot(path);
        Debug.Log("[Polish test] screenshot " + path);
    }
}
