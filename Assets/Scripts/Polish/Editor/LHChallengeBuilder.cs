using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// POLISH (editor only): builds Challenge mode (LHChallenge) into the scene: 2 turret drones,
/// the escape-wave drone templates, spawn points in front of the exit gate, and the settings.
/// Tools > Polish > Use Classic Gameplay turns it all off again (the game then plays like before).
/// </summary>
public static class LHChallengeBuilder
{
    const string TurretMatPath = LHPolishUtil.MatDir + "/LH_DroneTurret.mat";
    static readonly Color TurretTint = new Color(0.8f, 0.62f, 1f);
    static readonly Color TurretEyes = new Color(0.75f, 0.3f, 1f);

    [MenuItem("Tools/Polish/4 - Build Challenge Mode (guards, alarm, turrets, escape)")]
    public static void Build()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.path.EndsWith("SampleScene3DOnly.unity"))
        {
            EditorUtility.DisplayDialog("Polish", "Open Assets/Scenes/SampleScene3DOnly first.", "OK");
            return;
        }
        LHLookState st = Object.FindObjectOfType<LHLookState>(true);
        if (st == null || !st.Built || !st.NewLookActive || st.MainEnemy == null)
        {
            EditorUtility.DisplayDialog("Polish", "Challenge mode uses the new map. Build it / switch to it first (Tools > Polish > 2 - Build New Look, or Use New Look).", "OK");
            return;
        }
        var log = new StringBuilder();

        // rebuilding: throw the previous one away
        foreach (var old in Object.FindObjectsOfType<LHChallenge>(true)) Object.DestroyImmediate(old.gameObject);

        var root = new GameObject("LH Challenge Mode");
        var ch = root.AddComponent<LHChallenge>();
        ch.WantOn = true;
        Material turretMat = MakeTurretMaterial();
        // the solid glowing middle of the turret orb (bright enough to bloom)
        LHPolishUtil.UnlitMat(LHPolishUtil.FxDir + "/fx_orb_core.mat", new Color(1.7f, 0.9f, 2.4f));

        // escape-wave templates (switched off - copies are made when the gate opens)
        GameObject meleeTpl = MakeDrone(st.MainEnemy, root.transform, "Escape Drone Template", false, turretMat);
        GameObject turretTpl = MakeDrone(st.MainEnemy, root.transform, "Escape Turret Template", true, turretMat);
        meleeTpl.SetActive(false);
        turretTpl.SetActive(false);
        ch.MeleeTemplate = meleeTpl;
        ch.TurretTemplate = turretTpl;

        // turret drones stand on the path (long sight lines): the north-east bend between Column Circle and
        // Banner Camp, and the west side between Statue Ruins and Fallen Tower
        Vector2[] posts = { new Vector2(-302f, 261f), new Vector2(-384f, 228f) };
        var turrets = new List<EnemyBehavior>();
        for (int i = 0; i < posts.Length; i++)
        {
            Vector3 p = Ground(posts[i]);
            if (NavMesh.SamplePosition(p, out NavMeshHit hit, 12f, NavMesh.AllAreas)) p = hit.position;
            else log.AppendLine("WARNING: no NavMesh near turret post " + posts[i]);
            GameObject t = MakeDrone(st.MainEnemy, root.transform, "Turret Drone " + (i + 1), true, turretMat);
            t.transform.position = p + Vector3.up * 0.5f;
            t.SetActive(true);
            turrets.Add(t.GetComponent<EnemyBehavior>());
            log.AppendLine("turret " + (i + 1) + " at " + p.ToString("F1"));
        }
        ch.Turrets = turrets.ToArray();

        // escape spawn points: along the path to the gate (it leads to the nearest shrine), staggered
        Vector3 gate = st.Gate != null ? st.Gate.transform.position : Ground(new Vector2(-359f, 306f));
        var cells = Object.FindObjectsOfType<ItemBehavior>();
        Vector3 nearest = cells.Length > 0 ? cells.OrderBy(c => Vector3.Distance(c.transform.position, gate)).First().transform.position : gate + Vector3.back * 40f;
        Vector3 toMap = nearest - gate;
        toMap.y = 0f;
        toMap.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, toMap);
        Vector3[] raw = { gate + toMap * 11f + side * 4f, gate + toMap * 17f - side * 4f, gate + toMap * 23f + side * 2f };
        var spawns = new List<Vector3>();
        foreach (var r in raw)
        {
            Vector3 p = Ground(new Vector2(r.x, r.z));
            if (NavMesh.SamplePosition(p, out NavMeshHit hit, 8f, NavMesh.AllAreas)) p = hit.position;
            else log.AppendLine("WARNING: no NavMesh near escape spawn " + p.ToString("F1"));
            spawns.Add(p);
            log.AppendLine("escape spawn at " + p.ToString("F1"));
        }
        ch.EscapeSpawns = spawns.ToArray();
        ch.EscapeSpawnIsTurret = new[] { false, true, false };
        log.AppendLine("escape path direction " + toMap.ToString("F2"));

        EditorUtility.SetDirty(ch);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Directory.CreateDirectory("Temp");
        File.WriteAllText("Temp/LHChallenge.txt", log.ToString());
        Debug.Log("[Polish] Challenge mode built (now ON).\n" + log);
    }

    [MenuItem("Tools/Polish/Use Challenge Gameplay")]
    public static void UseChallenge() { SetOn(true); }

    [MenuItem("Tools/Polish/Use Classic Gameplay")]
    public static void UseClassic() { SetOn(false); }

    static void SetOn(bool on)
    {
        LHChallenge ch = Object.FindObjectOfType<LHChallenge>(true);
        if (ch == null)
        {
            if (on) EditorUtility.DisplayDialog("Polish", "Build challenge mode first (Tools > Polish > 4 - Build Challenge Mode).", "OK");
            else Debug.Log("[Polish] Classic gameplay (challenge mode is not built).");
            return;
        }
        ch.WantOn = on;
        LHLookState st = Object.FindObjectOfType<LHLookState>(true);
        bool newLook = st != null && st.NewLookActive;
        ch.gameObject.SetActive(on && newLook);
        EditorUtility.SetDirty(ch);
        EditorUtility.SetDirty(ch.gameObject);
        Scene scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Polish] Now using " + (on ? "CHALLENGE" : "CLASSIC") + " gameplay" + (on && !newLook ? " (it only runs with the new look)" : "") + ".");
    }

    /// <summary>Called by Use Old / New Look so challenge drones never float around the old map.</summary>
    public static void FollowLook(bool newLook)
    {
        LHChallenge ch = Object.FindObjectOfType<LHChallenge>(true);
        if (ch == null) return;
        ch.gameObject.SetActive(newLook && ch.WantOn);
        EditorUtility.SetDirty(ch.gameObject);
    }

    // ------------------------------------------------------------------ helpers

    static GameObject MakeDrone(EnemyBehavior main, Transform parent, string name, bool turret, Material turretMat)
    {
        GameObject copy = Object.Instantiate(main.gameObject, parent);
        copy.name = name;
        copy.transform.rotation = Quaternion.identity;
        var eb = copy.GetComponent<EnemyBehavior>();
        eb.PatrolRoute = null;
        Transform dm = copy.transform.Find("Drone Model");
        foreach (var r in copy.GetComponentsInChildren<Renderer>(true))
        {
            bool keep = (dm != null && r.transform.IsChildOf(dm)) || r.name == "Back" || r.name == "Fill";
            if (!keep) r.enabled = false;
        }
        if (turret)
        {
            eb.Ranged = true;
            eb.PatrolSpeed = 2f;
            eb.ChaseSpeed = 4.5f;
            eb.SightRange = 24f;
            eb.SightAngle = 220f;
            eb.NoticeRange = 6f;
            eb.LoseRange = 34f;
            eb.LoseTime = 4.5f;
            eb.HearShotRange = 20f;
            eb.OrbDamage = 1;
            eb.RangedCooldown = 2.0f;
            eb.RangedWindup = 0.6f;
            if (dm != null)
            {
                dm.localScale = dm.localScale * 1.25f;
                foreach (var r in dm.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                        if (turretMat != null && mats[i] != null && mats[i].name == "LH_Drone") mats[i] = turretMat;
                    r.sharedMaterials = mats;
                }
            }
            var vis = copy.GetComponent<LHEnemyVisual>();
            if (vis != null) vis.ChaseEyeColor = TurretEyes;
        }
        EditorUtility.SetDirty(eb);
        return copy;
    }

    static Material MakeTurretMaterial()
    {
        var src = AssetDatabase.LoadAssetAtPath<Material>(LHPolishUtil.MatDir + "/LH_Drone.mat");
        if (src == null) { Debug.LogWarning("[Polish] LH_Drone.mat not found - turret drones keep the normal colour."); return null; }
        var m = new Material(src);
        m.SetColor("_BaseColor", TurretTint);
        return LHPolishUtil.SaveMat(m, TurretMatPath);
    }

    static Vector3 Ground(Vector2 p)
    {
        Terrain t = Terrain.activeTerrain != null ? Terrain.activeTerrain : Object.FindObjectOfType<Terrain>();
        float y = t != null ? t.SampleHeight(new Vector3(p.x, 0f, p.y)) + t.transform.position.y : 0f;
        return new Vector3(p.x, y, p.y);
    }
}
