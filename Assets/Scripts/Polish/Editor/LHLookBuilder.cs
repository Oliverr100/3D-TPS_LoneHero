using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using static LHPolishUtil;

/// <summary>
/// POLISH (editor only): Tools > Polish > 2 - Build New Look.
/// Robot hero + patrol drones (Kenney CC0 models), the redesigned map (4 power cell shrines,
/// exit gate, repair kits, 5 drones, map edges), fog and better trees.
/// Everything new sits under "LH Map (new look)"; Use Old Look / Use New Look switch back and forth.
/// </summary>
public static class LHLookBuilder
{
    const string R = "Assets/Polish/Models/Robots/";
    const string A = "Assets/Polish/Models/Arena/";
    const float ArenaScale = 4.5f;

    static Terrain _terrain;
    static Material _arenaMat, _heroMat, _fpsMat, _glowMat, _beamMat, _lampMat, _kitMat, _kitWhiteMat;
    static readonly List<Vector4> _clearings = new List<Vector4>(); // x, z, radius
    static StringBuilder _log;

    // ------------------------------------------------------------------ menu

    [MenuItem("Tools/Polish/2 - Build New Look (hero, drones, map, lighting)")]
    public static void Build()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.path.EndsWith("SampleScene3DOnly.unity"))
        {
            EditorUtility.DisplayDialog("Polish", "Open Assets/Scenes/SampleScene3DOnly first.", "OK");
            return;
        }
        _log = new StringBuilder();
        _terrain = Object.FindObjectOfType<Terrain>();
        LHLookState st = State();

        // rebuilding: go back to the old look first, then throw the previous new look away
        if (st.Built)
        {
            ApplyLook(st, false);
            if (st.MapRoot != null) Object.DestroyImmediate(st.MapRoot);
            if (st.NewOnlyObjects != null) foreach (var go in st.NewOnlyObjects) if (go != null) Object.DestroyImmediate(go);
        }

        MakeMaterials();
        GameObject player = GameObject.Find("Player");
        GameObject gmGo = GameObject.Find("Game Manager");
        var gm = gmGo.GetComponent<GameBehavior>();
        EnemyBehavior mainEnemy = Object.FindObjectsOfType<EnemyBehavior>(true).First(e => e.name == "Enemy");
        ItemBehavior[] items = Object.FindObjectsOfType<ItemBehavior>(true).OrderBy(i => i.name).ToArray();
        Light sun = RenderSettings.sun != null ? RenderSettings.sun : Object.FindObjectsOfType<Light>().First(l => l.type == LightType.Directional);

        // ---------- remember the old look
        st.OldFog = RenderSettings.fog; st.OldFogMode = RenderSettings.fogMode; st.OldFogColor = RenderSettings.fogColor;
        st.OldFogDensity = RenderSettings.fogDensity; st.OldFogStart = RenderSettings.fogStartDistance; st.OldFogEnd = RenderSettings.fogEndDistance;
        st.OldSunRot = sun.transform.rotation; st.OldSunIntensity = sun.intensity;
        st.OldBillboardDistance = _terrain.treeBillboardDistance; st.OldFullLodCount = _terrain.treeMaximumFullLODCount;
        st.OldTrees = _terrain.terrainData.treeInstances.Select(ToRec).ToArray();
        st.MainEnemy = mainEnemy;
        st.OldRoute = mainEnemy.PatrolRoute;
        var pb = player.GetComponent<MyPlayerBehaviour>();
        st.OldMuzzle = pb.Muzzle;
        var moved = new List<Transform> { player.transform, mainEnemy.transform };
        moved.AddRange(items.Select(i => i.transform));
        st.Moved = moved.ToArray();
        st.OldPos = st.Moved.Select(t => t.position).ToArray();
        st.OldRot = st.Moved.Select(t => t.rotation).ToArray();

        // old things hidden in the new look: the test arena at the origin and the misplaced robot mesh
        var oldObjects = new List<GameObject>();
        foreach (string n in new[] { "Environment", "Patrol Route", "PatrolRoute" })
        {
            GameObject g = GameObject.Find(n);
            if (g != null) oldObjects.Add(g);
        }
        var oldRenderers = new List<Renderer>();
        Transform mo = player.transform.Find("Mesh");
        if (mo != null && mo.GetComponent<Renderer>() != null) oldRenderers.Add(mo.GetComponent<Renderer>());

        // ---------- build
        _clearings.Clear();
        var root = new GameObject("LH Map (new look)");
        var newOnly = new List<GameObject>();

        // hero
        Transform hero = BuildHero(player.transform, out Transform heroMuzzle);
        newOnly.Add(hero.gameObject);
        st.NewMuzzle = heroMuzzle;

        // main enemy becomes a drone (keeps its brain, gets a new body)
        GameObject drone = BuildDrone(mainEnemy, oldRenderers);
        newOnly.Add(drone);

        // map
        Transform props = Child(root.transform, "Props").transform;
        Transform shrines = Child(root.transform, "Power Cell Shrines").transform;
        Transform enemies = Child(root.transform, "Drones").transform;
        Transform routes = Child(root.transform, "Drone Patrol Routes").transform;
        Transform kits = Child(root.transform, "Repair Kits").transform;

        Vector2 spawn = new Vector2(-318f, 152f);
        Vector2 gatePos = new Vector2(-359f, 306f);
        Vector2[] shrinePos = { new Vector2(-293f, 229f), new Vector2(-401f, 244f), new Vector2(-342f, 263f), new Vector2(-372f, 198f) };
        string[] shrineNames = { "Banner Camp", "Statue Ruins", "Column Circle", "Fallen Tower" };

        BuildSpawn(props, spawn);
        LHExitGate gate = BuildGate(root.transform, gatePos);
        st.Gate = gate;
        Vector3[] cellSpots = new Vector3[4];
        cellSpots[0] = BuildBannerCamp(shrines, shrinePos[0]);
        cellSpots[1] = BuildStatueRuins(shrines, shrinePos[1]);
        cellSpots[2] = BuildColumnCircle(shrines, shrinePos[2]);
        cellSpots[3] = BuildFallenTower(shrines, shrinePos[3]);

        // drones: the main enemy guards the camp, 4 copies guard the other shrines and the gate
        Vector2[] guardSpots = { shrinePos[0], shrinePos[1], shrinePos[2], shrinePos[3], new Vector2(-357f, 291f) };
        float[] guardRadius = { 11f, 11f, 10f, 11f, 9f };
        mainEnemy.AttackCooldown = 1.8f;
        mainEnemy.AttackWindup = 0.4f;
        gm.HurtInvincibility = 1.0f;
        EditorUtility.SetDirty(gm);
        EditorUtility.SetDirty(mainEnemy);
        Transform mainRoute = MakeRoute(routes, "Route - " + shrineNames[0], guardSpots[0], guardRadius[0], 0f);
        st.NewRoute = mainRoute;
        for (int i = 1; i < guardSpots.Length; i++)
        {
            GameObject copy = Object.Instantiate(mainEnemy.gameObject, enemies);
            copy.name = "Drone " + (i + 1);
            string label = i < 4 ? shrineNames[i] : "Gate";
            Transform rt = MakeRoute(routes, "Route - " + label, guardSpots[i], guardRadius[i], i * 37f);
            var eb = copy.GetComponent<EnemyBehavior>();
            eb.PatrolRoute = rt;
            // the copy only shows its drone body (the old capsule parts stay hidden)
            Transform dm = copy.transform.Find("Drone Model");
            foreach (var r in copy.GetComponentsInChildren<Renderer>(true))
            {
                bool keep = (dm != null && r.transform.IsChildOf(dm)) || r.name == "Back" || r.name == "Fill";
                if (!keep) r.enabled = false;
            }
            copy.transform.position = rt.GetChild(0).position + Vector3.up * 1f;
            copy.SetActive(true);
        }

        // repair kits
        foreach (var p in new[] { new Vector2(-345f, 222f), new Vector2(-408f, 284f), new Vector2(-300f, 268f) })
            BuildRepairKit(kits, p);

        // map edges
        BuildBounds(root.transform);

        // lighting holder (the actual settings are global, stored in the state)
        Quaternion newSun = Quaternion.Euler(34f, -32f, 0f);
        st.NewSunRot = newSun;
        st.NewSunIntensity = st.OldSunIntensity;

        // ---------- new positions for moved things
        var newPos = new List<Vector3>();
        var newRot = new List<Quaternion>();
        newPos.Add(G(spawn.x, spawn.y, 1.3f)); newRot.Add(Quaternion.Euler(0f, 0f, 0f));
        newPos.Add(mainRoute.GetChild(0).position + Vector3.up * 1f); newRot.Add(Quaternion.identity);
        for (int i = 0; i < items.Length; i++)
        {
            newPos.Add(i < cellSpots.Length ? cellSpots[i] : items[i].transform.position);
            newRot.Add(items[i].transform.rotation);
        }
        st.NewPos = newPos.ToArray();
        st.NewRot = newRot.ToArray();

        // trees: clear space around everything that was built
        var newTrees = new List<LHLookState.TreeRec>();
        TerrainData td = _terrain.terrainData;
        Vector3 tp = _terrain.transform.position;
        int removed = 0;
        foreach (var t in st.OldTrees)
        {
            Vector3 w = Vector3.Scale(t.position, td.size) + tp;
            bool clear = false;
            foreach (var c in _clearings)
                if ((new Vector2(w.x - c.x, w.z - c.y)).sqrMagnitude < c.z * c.z) { clear = true; break; }
            if (clear) removed++; else newTrees.Add(t);
        }
        _log.AppendLine("trees removed for the new buildings: " + removed + " of " + st.OldTrees.Length);

        // detail pass: terrain textures, extra trees, rocks, bushes, grass, cloud shadows, pollen
        LHDetailBuilder.Build(st, root.transform, _terrain, _clearings, newTrees, _log);
        st.NewTrees = newTrees.ToArray();

        st.MapRoot = root;
        st.NewOnlyObjects = newOnly.ToArray();
        st.OldOnlyObjects = oldObjects.ToArray();
        st.OldOnlyRenderers = oldRenderers.ToArray();
        st.Built = true;

        ApplyLook(st, true);
        EditorUtility.SetDirty(st);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Directory.CreateDirectory("Temp");
        File.WriteAllText("Temp/LHLook.txt", _log.ToString());
        Debug.Log("[Polish] New look built.\n" + _log);
    }

    [MenuItem("Tools/Polish/Use Old Look")]
    public static void UseOld() { Switch(false); }

    [MenuItem("Tools/Polish/Use New Look")]
    public static void UseNew() { Switch(true); }

    static void Switch(bool newLook)
    {
        LHLookState st = Object.FindObjectOfType<LHLookState>(true);
        if (st == null || !st.Built) { EditorUtility.DisplayDialog("Polish", "Build the new look first (Tools > Polish > 2).", "OK"); return; }
        _terrain = Object.FindObjectOfType<Terrain>();
        ApplyLook(st, newLook);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        Debug.Log("[Polish] Now using the " + (newLook ? "NEW" : "OLD") + " look.");
    }

    static LHLookState State()
    {
        LHLookState st = Object.FindObjectOfType<LHLookState>(true);
        if (st != null) return st;
        var go = new GameObject("LH Look Switch");
        return go.AddComponent<LHLookState>();
    }

    static void ApplyLook(LHLookState st, bool newLook)
    {
        if (st.MapRoot != null) st.MapRoot.SetActive(newLook);
        if (st.NewOnlyObjects != null) foreach (var g in st.NewOnlyObjects) if (g != null) g.SetActive(newLook);
        if (st.OldOnlyObjects != null) foreach (var g in st.OldOnlyObjects) if (g != null) g.SetActive(!newLook);
        if (st.OldOnlyRenderers != null) foreach (var r in st.OldOnlyRenderers) if (r != null) r.enabled = !newLook;
        if (st.Moved != null)
            for (int i = 0; i < st.Moved.Length; i++)
            {
                if (st.Moved[i] == null) continue;
                st.Moved[i].SetPositionAndRotation(newLook ? st.NewPos[i] : st.OldPos[i], newLook ? st.NewRot[i] : st.OldRot[i]);
                EditorUtility.SetDirty(st.Moved[i]);
            }
        if (st.MainEnemy != null) { st.MainEnemy.PatrolRoute = newLook ? st.NewRoute : st.OldRoute; EditorUtility.SetDirty(st.MainEnemy); }
        var player = GameObject.Find("Player");
        if (player != null)
        {
            var pb = player.GetComponent<MyPlayerBehaviour>();
            pb.Muzzle = newLook ? st.NewMuzzle : st.OldMuzzle;
            EditorUtility.SetDirty(pb);
        }
        var gm = Object.FindObjectOfType<GameBehavior>();
        if (gm != null) { gm.ExitGate = newLook ? st.Gate : null; EditorUtility.SetDirty(gm); }

        Light sun = RenderSettings.sun != null ? RenderSettings.sun : Object.FindObjectsOfType<Light>().FirstOrDefault(l => l.type == LightType.Directional);
        if (sun != null)
        {
            sun.transform.rotation = newLook ? st.NewSunRot : st.OldSunRot;
            sun.intensity = newLook ? st.NewSunIntensity : st.OldSunIntensity;
            EditorUtility.SetDirty(sun);
            EditorUtility.SetDirty(sun.transform);
        }
        if (newLook)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.73f, 0.81f, 0.88f);
            RenderSettings.fogDensity = 0.0052f;
        }
        else
        {
            RenderSettings.fog = st.OldFog; RenderSettings.fogMode = st.OldFogMode; RenderSettings.fogColor = st.OldFogColor;
            RenderSettings.fogDensity = st.OldFogDensity; RenderSettings.fogStartDistance = st.OldFogStart; RenderSettings.fogEndDistance = st.OldFogEnd;
        }

        if (_terrain == null) _terrain = Object.FindObjectOfType<Terrain>();
        if (_terrain != null)
        {
            // far trees used to turn into brown flat pictures 50 m away; keep the real 3D trees much further
            _terrain.treeBillboardDistance = newLook ? 400f : st.OldBillboardDistance;
            _terrain.treeMaximumFullLODCount = newLook ? 600 : st.OldFullLodCount;
            TerrainData td = _terrain.terrainData;
            var recs = newLook ? st.NewTrees : st.OldTrees;
            GameObject[] protos = st.DetailBuilt ? (newLook ? st.NewTreePrefabs : st.OldTreePrefabs) : null;
            bool growing = protos != null && protos.Length > td.treePrototypes.Length;
            if (protos != null && growing) SetPrototypes(td, protos);
            if (recs != null && recs.Length > 0) td.SetTreeInstances(recs.Select(FromRec).ToArray(), true);
            if (protos != null && !growing) SetPrototypes(td, protos);
            if (st.DetailBuilt)
            {
                TerrainLayer[] layers = newLook ? st.NewTerrainLayers : st.OldTerrainLayers;
                float[,,] paint = LHDetailBuilder.LoadAlpha(newLook ? st.NewAlphaPath : st.OldAlphaPath);
                if (layers != null && layers.Length > 0 && paint != null && paint.GetLength(2) == layers.Length)
                {
                    td.terrainLayers = layers;
                    td.SetAlphamaps(0, 0, paint);
                }
                else Debug.LogWarning("[Polish] Terrain paint file missing - terrain textures not switched.");
                _terrain.heightmapPixelError = newLook ? 1.5f : st.OldPixelError;
                _terrain.drawInstanced = newLook || st.OldDrawInstanced;
            }
            _terrain.Flush();
            EditorUtility.SetDirty(td);
            EditorUtility.SetDirty(_terrain);
        }
        st.NewLookActive = newLook;
        EditorUtility.SetDirty(st);
        // challenge mode only exists on the new map
        LHChallengeBuilder.FollowLook(newLook);
    }

    // ------------------------------------------------------------------ materials

    static void MakeMaterials()
    {
        EnsureFolder(MatDir);
        _arenaMat = LitMat(MatDir + "/LH_Arena.mat", Color.white, Tex(A + "arena_colormap.png", true, false, FilterMode.Point), null, 0.15f);
        _heroMat = LitMat(MatDir + "/LH_Hero.mat", Color.white, Tex(R + "hero_colormap.png", true, false, FilterMode.Point), null, 0.35f);
        _fpsMat = LitMat(MatDir + "/LH_Drone.mat", Color.white, Tex(R + "fps_colormap.png", true, false, FilterMode.Point), null, 0.35f);
        _glowMat = LitMat(MatDir + "/LH_DroneGlow.mat", Color.white, Tex(R + "fps_colormap.png", true, false, FilterMode.Point), Color.black, 0.5f);
        _beamMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/LH_Beam.mat");
        _lampMat = LitMat(MatDir + "/LH_Lamp.mat", new Color(1f, 0.3f, 0.25f), null, new Color(1f, 0.3f, 0.25f) * 3f, 0.8f);
        _kitMat = LitMat(MatDir + "/LH_RepairKit.mat", new Color(1f, 0.3f, 0.3f), null, new Color(1f, 0.2f, 0.2f) * 1.6f, 0.6f);
        _kitWhiteMat = LitMat(MatDir + "/LH_RepairKitWhite.mat", Color.white, null, Color.white * 0.8f, 0.6f);
        AssetDatabase.SaveAssets();
    }

    // ------------------------------------------------------------------ helpers

    static Mesh LoadMesh(string path)
    {
        Mesh m = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault();
        if (m == null) Debug.LogError("[Polish] Could not load a mesh from " + path);
        return m;
    }

    static Vector3 F(float x, float y, float z) => new Vector3(-x, y, z); // glTF -> Unity (the OBJ importer mirrors X)

    static float H(float x, float z) => _terrain.SampleHeight(new Vector3(x, 0f, z)) + _terrain.transform.position.y;
    static Vector3 G(float x, float z, float up = 0f) => new Vector3(x, H(x, z) + up, z);

    static GameObject MeshObj(string name, Mesh mesh, Material mat, Transform parent, Vector3 lpos, Quaternion lrot, Vector3 lscale, bool collider)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lpos;
        go.transform.localRotation = lrot;
        go.transform.localScale = lscale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        if (collider && mesh != null) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        return go;
    }

    /// <summary>Places a Kenney arena piece on the ground.</summary>
    static GameObject Prop(Transform parent, string model, float x, float z, float yaw, float scale = ArenaScale, bool collider = true, bool obstacle = true, float sink = 0.15f)
    {
        Mesh mesh = LoadMesh(A + model + ".obj");
        var go = MeshObj(model, mesh, _arenaMat, parent, Vector3.zero, Quaternion.identity, Vector3.one * scale, collider);
        go.transform.position = G(x, z, -sink);
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.isStatic = false;
        if (obstacle && mesh != null)
        {
            var ob = go.AddComponent<NavMeshObstacle>();
            ob.shape = NavMeshObstacleShape.Box;
            ob.center = mesh.bounds.center;
            ob.size = mesh.bounds.size;
            ob.carving = true;
            ob.carveOnlyStationary = true;
        }
        return go;
    }

    static void Clearing(float x, float z, float r) { _clearings.Add(new Vector4(x, z, r, 0f)); }

    /// <summary>Pedestal with the power cell spot on top. Returns where the cell should float.</summary>
    static Vector3 Pedestal(Transform parent, float x, float z)
    {
        GameObject p = Prop(parent, "block", x, z, 0f, 2.2f, true, true, 0.05f);
        p.name = "Pedestal";
        Prop(parent, "floor-detail", x, z, 0f, 4.4f, false, false, 0.02f).name = "Pedestal base";
        return G(x, z, 1.1f + 1.35f);
    }

    static Transform MakeRoute(Transform parent, string name, Vector2 center, float radius, float startAngle)
    {
        var route = new GameObject(name).transform;
        route.SetParent(parent, false);
        route.position = G(center.x, center.y);
        for (int i = 0; i < 4; i++)
        {
            float a = (startAngle + i * 90f + Random.Range(-15f, 15f)) * Mathf.Deg2Rad;
            float r = radius * Random.Range(0.8f, 1.1f);
            Vector3 p = G(center.x + Mathf.Cos(a) * r, center.y + Mathf.Sin(a) * r);
            if (NavMesh.SamplePosition(p, out NavMeshHit hit, 8f, NavMesh.AllAreas)) p = hit.position;
            var wp = new GameObject("Waypoint " + (i + 1)).transform;
            wp.SetParent(route, false);
            wp.position = p;
        }
        return route;
    }

    // ------------------------------------------------------------------ hero + drone

    static Transform BuildHero(Transform player, out Transform muzzle)
    {
        Transform old = player.Find("Hero Model");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var cap = player.GetComponent<CapsuleCollider>();
        float bottom = cap != null ? cap.center.y - cap.height * 0.5f : -1f;
        var root = new GameObject("Hero Model").transform;
        root.SetParent(player, false);
        root.localPosition = new Vector3(cap != null ? cap.center.x : 0f, bottom, 0f);
        root.localScale = Vector3.one * 1.9f;
        Quaternion id = Quaternion.identity;
        Vector3 one = Vector3.one;
        Vector3 torsoP = F(0f, 0.2f, -0.02375f);
        MeshObj("leg-left", LoadMesh(R + "hero-leg-left.obj"), _heroMat, root, F(0.125f, 0.2f, -0.02375f), id, one, false);
        MeshObj("leg-right", LoadMesh(R + "hero-leg-right.obj"), _heroMat, root, F(-0.125f, 0.2f, -0.02375f), id, one, false);
        GameObject torso = MeshObj("torso", LoadMesh(R + "hero-torso.obj"), _heroMat, root, torsoP, id, one, false);
        MeshObj("arm-left", LoadMesh(R + "hero-arm-left.obj"), _heroMat, torso.transform, F(0.3f, 0.375f, -0.02375f) - torsoP, id, one, false);
        GameObject armR = MeshObj("arm-right", LoadMesh(R + "hero-arm-right.obj"), _heroMat, torso.transform, F(-0.3f, 0.3195f, -0.02375f) - torsoP, id, one, false);
        MeshObj("antenna", LoadMesh(R + "hero-antenna.obj"), _heroMat, torso.transform, F(0f, 0.8f, -0.02375f) - torsoP, id, one, false);
        GameObject blaster = MeshObj("Blaster", LoadMesh(R + "blaster.obj"), _fpsMat, armR.transform, new Vector3(0.1f, -0.13f, -0.05f), id, one * 0.3f, false);
        muzzle = new GameObject("Muzzle").transform;
        muzzle.SetParent(blaster.transform, false);
        muzzle.localPosition = new Vector3(0f, 0.45f, 1.0f);
        var anim = root.gameObject.AddComponent<LHHeroAnimator>();
        anim.Player = player.GetComponent<MyPlayerBehaviour>();
        _log.AppendLine("hero built");
        return root;
    }

    static GameObject BuildDrone(EnemyBehavior enemy, List<Renderer> oldRenderers)
    {
        Transform t = enemy.transform;
        Transform old = t.Find("Drone Model");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        // the old capsule body is hidden in the new look (colliders stay)
        foreach (var r in t.GetComponentsInChildren<Renderer>(true))
        {
            if (r.transform.IsChildOf(t) && r.GetComponentInParent<LHEnemyVisual>() != null && r.transform.parent != null && r.transform.parent.name == "Health Bar") continue;
            if (r.name == "Back" || r.name == "Fill") continue;
            oldRenderers.Add(r);
        }
        var root = new GameObject("Drone Model").transform;
        root.SetParent(t, false);
        root.localPosition = new Vector3(0f, -0.75f, 0f);
        root.localScale = Vector3.one * 2.2f;
        Quaternion id = Quaternion.identity;
        Vector3 one = Vector3.one;
        Vector3 torsoP = F(0f, 0f, -0.02375f);
        GameObject torso = MeshObj("torso", LoadMesh(R + "drone-torso.obj"), _fpsMat, root, torsoP, id, one, false);
        GameObject ant = MeshObj("antenna", LoadMesh(R + "drone-antenna.obj"), _glowMat, torso.transform, F(0f, 0.6f, -0.02375f) - torsoP, id, one, false);
        MeshObj("blaster-left", LoadMesh(R + "drone-blaster-left.obj"), _fpsMat, torso.transform, F(0.3f, 0.3f, -0.02375f) - torsoP, id, one, false);
        MeshObj("blaster-right", LoadMesh(R + "drone-blaster-right.obj"), _fpsMat, torso.transform, F(-0.3f, 0.3f, -0.02375f) - torsoP, id, one, false);
        // a solid body the size of the drone model (so the camera and the player bump into it)
        var body = torso.AddComponent<SphereCollider>();
        body.center = new Vector3(0f, 0.42f, 0f);
        body.radius = 0.42f;
        var vis = enemy.GetComponent<LHEnemyVisual>();
        if (vis == null) vis = enemy.gameObject.AddComponent<LHEnemyVisual>();
        vis.Body = root;
        vis.EyeRenderers = new[] { ant.GetComponent<Renderer>() };
        vis.IconHeight = 2.3f;
        if (vis.HealthBar != null) vis.HealthBar.localPosition = new Vector3(0f, 2.05f, 0f);
        EditorUtility.SetDirty(vis);
        _log.AppendLine("drone body built on " + enemy.name);
        return root.gameObject;
    }

    // ------------------------------------------------------------------ places

    static void BuildSpawn(Transform parent, Vector2 p)
    {
        var g = new GameObject("Start Area").transform;
        g.SetParent(parent, false);
        Prop(g, "block", p.x + 4.5f, p.y - 1f, 15f, 1.5f);
        Prop(g, "block", p.x + 5f, p.y + 0.8f, -10f, 1.2f);
        Prop(g, "column-damaged", p.x + 5.5f, p.y + 4f, 20f, 3.5f);
        Prop(g, "bricks", p.x - 5f, p.y + 2f, 40f, 3.5f, true, false);
        Prop(g, "banner", p.x - 4.5f, p.y - 2.5f, 20f, 3.2f, false, false);
        Clearing(p.x, p.y, 6f);
    }

    static LHExitGate BuildGate(Transform parent, Vector2 p)
    {
        var root = new GameObject("Exit Gate").transform;
        root.SetParent(parent, false);
        root.position = G(p.x, p.y, -0.15f);
        GameObject frame = MeshObj("Gate Frame", LoadMesh(A + "gate-wall-gate.obj"), _arenaMat, root, Vector3.zero, Quaternion.identity, Vector3.one * ArenaScale, true);
        GameObject bars = MeshObj("Gate Bars", LoadMesh(A + "gate-gate.obj"), _arenaMat, root, Vector3.zero, Quaternion.identity, Vector3.one * ArenaScale, false);
        var bc = bars.AddComponent<BoxCollider>();
        Mesh bm = bars.GetComponent<MeshFilter>().sharedMesh;
        if (bm != null) { bc.center = bm.bounds.center; bc.size = bm.bounds.size; }
        // walls either side, a column at each end
        for (int side = -1; side <= 1; side += 2)
        {
            for (int k = 1; k <= 2; k++)
            {
                float x = p.x + side * ArenaScale * k;
                Prop(root, "wall", x, p.y, 0f);
            }
            Prop(root, "column", p.x + side * ArenaScale * 2.65f, p.y, 0f, ArenaScale * 1.15f);
        }
        // lamps on the gate (red = locked, green = open)
        var lamps = new List<Light>();
        var lampRs = new List<Renderer>();
        for (int side = -1; side <= 1; side += 2)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            s.name = "Lamp";
            RemoveCollider(s);
            s.transform.SetParent(root, false);
            s.transform.localPosition = new Vector3(side * ArenaScale * 0.42f, ArenaScale * 1.05f, 0f);
            s.transform.localScale = Vector3.one * 0.6f;
            s.GetComponent<Renderer>().sharedMaterial = _lampMat;
            lampRs.Add(s.GetComponent<Renderer>());
            var lg = new GameObject("Lamp Light");
            lg.transform.SetParent(s.transform, false);
            var li = lg.AddComponent<Light>();
            li.type = LightType.Point; li.range = 9f; li.intensity = 3f; li.shadows = LightShadows.None;
            lamps.Add(li);
        }
        // beam that appears when the gate opens
        var beam = new GameObject("Open Beam").transform;
        beam.SetParent(root, false);
        Quad(beam, "Beam A", _beamMat, new Vector3(0f, 16f, 0f), new Vector3(3f, 32f, 1f), Quaternion.identity);
        Quad(beam, "Beam B", _beamMat, new Vector3(0f, 16f, 0f), new Vector3(3f, 32f, 1f), Quaternion.Euler(0f, 90f, 0f));
        beam.gameObject.SetActive(false);
        // walking into this box = escaping (or "locked" message)
        var trig = root.gameObject.AddComponent<BoxCollider>();
        trig.isTrigger = true;
        trig.center = new Vector3(0f, 2f, 0f);
        trig.size = new Vector3(4f, 4f, 7f);
        var ob = frame.AddComponent<NavMeshObstacle>();
        ob.shape = NavMeshObstacleShape.Box;
        ob.size = new Vector3(1f, 1f, 0.6f);
        ob.center = new Vector3(0f, 0.5f, 0f);
        ob.carving = true;
        var gate = root.gameObject.AddComponent<LHExitGate>();
        gate.Bars = bars.transform;
        gate.OpenHeight = ArenaScale * 0.85f;
        gate.Lamps = lamps.ToArray();
        gate.LampRenderers = lampRs.ToArray();
        gate.Beam = beam;
        Clearing(p.x, p.y, 8f);
        Clearing(p.x - 7f, p.y, 6f);
        Clearing(p.x + 7f, p.y, 6f);
        Clearing(p.x - 12f, p.y, 4f);
        Clearing(p.x + 12f, p.y, 4f);
        Clearing(p.x, p.y - 8f, 6f);
        _log.AppendLine("gate built");
        return gate;
    }

    static Vector3 BuildBannerCamp(Transform parent, Vector2 p)
    {
        var g = new GameObject("Shrine - Banner Camp").transform;
        g.SetParent(parent, false);
        Prop(g, "wall", p.x + 6f, p.y - 2.3f, 90f);
        Prop(g, "wall", p.x + 6f, p.y + 2.2f, 90f);
        Prop(g, "column", p.x + 6f, p.y + 5.6f, 0f, 4.8f);
        Prop(g, "column-damaged", p.x + 6f, p.y - 5.6f, 0f, 4.8f);
        Prop(g, "banner", p.x + 4.2f, p.y - 2.3f, -90f, 3.4f, false, false);
        Prop(g, "banner", p.x + 4.2f, p.y + 2.2f, -90f, 3.4f, false, false);
        Prop(g, "weapon-rack", p.x + 3.8f, p.y + 5f, -90f, 3.2f, true, false);
        Prop(g, "trophy", p.x - 4f, p.y + 4f, 30f, 3f, true, false);
        Prop(g, "bricks", p.x - 3.5f, p.y - 4.5f, 70f, 3.2f, true, false);
        Clearing(p.x + 2f, p.y, 9f);
        return Pedestal(g, p.x, p.y);
    }

    static Vector3 BuildStatueRuins(Transform parent, Vector2 p)
    {
        var g = new GameObject("Shrine - Statue Ruins").transform;
        g.SetParent(parent, false);
        Prop(g, "statue", p.x - 5f, p.y, 90f, 4.2f);
        Prop(g, "column", p.x - 3f, p.y - 5f, 0f);
        Prop(g, "column-damaged", p.x - 3f, p.y + 5f, 35f);
        Prop(g, "column-damaged", p.x + 3.5f, p.y - 5.5f, 70f);
        Prop(g, "column", p.x + 3.5f, p.y + 5.5f, 0f);
        Prop(g, "bricks", p.x + 5f, p.y + 1.5f, 20f, 3f, true, false);
        Prop(g, "bricks", p.x - 6.5f, p.y - 6f, 110f, 2.6f, true, false);
        Clearing(p.x - 1f, p.y, 9f);
        return Pedestal(g, p.x, p.y);
    }

    static Vector3 BuildColumnCircle(Transform parent, Vector2 p)
    {
        var g = new GameObject("Shrine - Column Circle").transform;
        g.SetParent(parent, false);
        for (int i = 0; i < 6; i++)
        {
            float a = (i * 60f + 15f) * Mathf.Deg2Rad;
            Prop(g, i % 2 == 0 ? "column" : "column-damaged", p.x + Mathf.Cos(a) * 6.5f, p.y + Mathf.Sin(a) * 6.5f, i * 47f);
        }
        Prop(g, "border-straight", p.x, p.y - 3.2f, 0f, 3f, false, false);
        Prop(g, "border-straight", p.x, p.y + 3.2f, 180f, 3f, false, false);
        Prop(g, "bricks", p.x + 8.5f, p.y + 2f, 150f, 2.8f, true, false);
        Clearing(p.x, p.y, 9f);
        return Pedestal(g, p.x, p.y);
    }

    static Vector3 BuildFallenTower(Transform parent, Vector2 p)
    {
        var g = new GameObject("Shrine - Fallen Tower").transform;
        g.SetParent(parent, false);
        Prop(g, "wall-corner", p.x - 5f, p.y + 5f, 0f);
        Prop(g, "wall", p.x - 0.5f, p.y + 5f, 0f);
        Prop(g, "wall", p.x - 5f, p.y + 0.5f, 90f);
        Prop(g, "column-damaged", p.x + 4f, p.y + 5f, 0f);
        Prop(g, "column-damaged", p.x - 5f, p.y - 4f, 80f);
        Prop(g, "stairs", p.x + 4.5f, p.y - 3f, 180f, 3.4f);
        Prop(g, "bricks", p.x + 2f, p.y + 8f, 30f, 3.2f, true, false);
        Prop(g, "bricks", p.x - 8f, p.y - 2f, 100f, 3f, true, false);
        Prop(g, "block", p.x + 6.5f, p.y + 1.5f, 25f, 2.2f);
        Clearing(p.x - 1f, p.y + 1f, 9.5f);
        return Pedestal(g, p.x, p.y);
    }

    static void BuildRepairKit(Transform parent, Vector2 p)
    {
        var kit = new GameObject("Repair Kit");
        kit.transform.SetParent(parent, false);
        kit.transform.position = G(p.x, p.y, 1.2f);
        Material red = _kitMat, white = _kitWhiteMat;
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = "Box"; RemoveCollider(box);
        box.transform.SetParent(kit.transform, false);
        box.transform.localScale = new Vector3(0.9f, 0.9f, 0.9f);
        box.GetComponent<Renderer>().sharedMaterial = red;
        foreach (var s in new[] { new Vector3(0.22f, 0.62f, 0.94f), new Vector3(0.62f, 0.22f, 0.94f), new Vector3(0.94f, 0.22f, 0.62f), new Vector3(0.94f, 0.62f, 0.22f) })
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            c.name = "Cross"; RemoveCollider(c);
            c.transform.SetParent(box.transform, false);
            c.transform.localScale = s;
            c.GetComponent<Renderer>().sharedMaterial = white;
        }
        var trig = kit.AddComponent<SphereCollider>();
        trig.isTrigger = true;
        trig.radius = 1.4f;
        var vis = kit.AddComponent<LHItemVisual>();
        vis.Glow = new Color(1f, 0.35f, 0.35f);
        vis.SparklesPerSecond = 2f;
        vis.BobHeight = 0.18f;
        var lg = new GameObject("Glow Light");
        lg.transform.SetParent(kit.transform, false);
        var li = lg.AddComponent<Light>();
        li.type = LightType.Point; li.color = new Color(1f, 0.35f, 0.35f); li.range = 4f; li.intensity = 1.5f; li.shadows = LightShadows.None;
        vis.GlowLight = li;
        kit.AddComponent<LHRepairKit>();
        Clearing(p.x, p.y, 2.5f);
    }

    static void BuildBounds(Transform parent)
    {
        var b = new GameObject("Map Edges (invisible walls)").transform;
        b.SetParent(parent, false);
        TerrainData td = _terrain.terrainData;
        Vector3 o = _terrain.transform.position;
        Vector3 s = td.size;
        void Wall(string n, Vector3 c, Vector3 size)
        {
            var w = new GameObject(n);
            w.transform.SetParent(b, false);
            w.transform.position = c;
            w.AddComponent<BoxCollider>().size = size;
            w.layer = 2; // Ignore Raycast: the camera and bullets ignore it
        }
        float h = 120f;
        Wall("North", new Vector3(o.x + s.x / 2, h / 2, o.z + s.z - 3f), new Vector3(s.x, h, 2f));
        Wall("South", new Vector3(o.x + s.x / 2, h / 2, o.z + 3f), new Vector3(s.x, h, 2f));
        Wall("East", new Vector3(o.x + s.x - 3f, h / 2, o.z + s.z / 2), new Vector3(2f, h, s.z));
        Wall("West", new Vector3(o.x + 3f, h / 2, o.z + s.z / 2), new Vector3(2f, h, s.z));
    }

    // ------------------------------------------------------------------ trees

    static void SetPrototypes(TerrainData td, GameObject[] prefabs)
    {
        td.treePrototypes = prefabs.Where(p => p != null).Select(p => new TreePrototype { prefab = p }).ToArray();
        td.RefreshPrototypes();
    }

    static LHLookState.TreeRec ToRec(TreeInstance t)
    {
        return new LHLookState.TreeRec
        {
            position = t.position, widthScale = t.widthScale, heightScale = t.heightScale, rotation = t.rotation,
            color = t.color, lightmapColor = t.lightmapColor, prototypeIndex = t.prototypeIndex
        };
    }

    static TreeInstance FromRec(LHLookState.TreeRec r)
    {
        return new TreeInstance
        {
            position = r.position, widthScale = r.widthScale, heightScale = r.heightScale, rotation = r.rotation,
            color = r.color, lightmapColor = r.lightmapColor, prototypeIndex = r.prototypeIndex
        };
    }
}
