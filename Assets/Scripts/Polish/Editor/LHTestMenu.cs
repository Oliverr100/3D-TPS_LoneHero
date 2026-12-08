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

    [MenuItem("Tools/Polish/Test/Go to the nearest power cell")]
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

    static int _shot;

    [MenuItem("Tools/Polish/Test/Save screenshot _F9")]
    static void Screenshot()
    {
        System.IO.Directory.CreateDirectory("Temp/Shots");
        string path = "Temp/Shots/play_" + (++_shot) + ".png";
        ScreenCapture.CaptureScreenshot(path);
        Debug.Log("[Polish test] screenshot " + path);
    }
}
