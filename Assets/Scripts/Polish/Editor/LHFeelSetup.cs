using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using static LHPolishUtil;

/// <summary>
/// POLISH (editor only): Tools > Polish > 1 - Apply Game Feel.
/// Makes the effect materials, upgrades the bullet prefab, and adds the polish parts to the
/// player, enemies, power cells and camera in SampleScene3DOnly. Safe to run more than once.
/// </summary>
public static class LHFeelSetup
{
    static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }

    [MenuItem("Tools/Polish/1 - Apply Game Feel (camera, effects, sounds)")]
    public static void Apply()
    {
        var log = new StringBuilder();
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.path.EndsWith("SampleScene3DOnly.unity"))
        {
            EditorUtility.DisplayDialog("Polish", "Open Assets/Scenes/SampleScene3DOnly first.", "OK");
            return;
        }

        EnsureFolder(FxDir);
        EnsureFolder(MatDir);

        // ---------- textures + materials
        var soft = Tex("Assets/Polish/Textures/fx_soft.png");
        var spark = Tex("Assets/Polish/Textures/fx_spark.png");
        var ring = Tex("Assets/Polish/Textures/fx_ring.png");
        var puff = Tex("Assets/Polish/Textures/fx_puff.png");
        var trail = Tex("Assets/Polish/Textures/fx_trail.png");
        var beam = Tex("Assets/Polish/Textures/fx_beam.png", true, false);
        var star = Tex("Assets/Polish/Sprites/particle.png");
        ParticleMat(FxDir + "/fx_add_soft.mat", soft, true, Color.white);
        ParticleMat(FxDir + "/fx_add_streak.mat", spark, true, Color.white);
        ParticleMat(FxDir + "/fx_alpha_smoke.mat", puff, false, Color.white);
        ParticleMat(FxDir + "/fx_add_star.mat", star, true, Color.white);
        ParticleMat(FxDir + "/fx_add_ring.mat", ring, true, Color.white);
        Material trailMat = ParticleMat(MatDir + "/LH_Trail.mat", trail, true, Color.white);
        Material beamMat = ParticleMat(MatDir + "/LH_Beam.mat", beam, true, new Color(0.45f, 1f, 0.4f, 0.5f));
        Material bulletMat = LitMat(MatDir + "/LH_Bullet.mat", new Color(0.7f, 0.95f, 1f), null, new Color(0.35f, 0.85f, 1f) * 5f);
        Material cellMat = LitMat(MatDir + "/LH_PowerCell.mat", new Color(0.5f, 1f, 0.45f), null, new Color(0.3f, 1f, 0.25f) * 2.2f, 0.75f);
        Material barBack = UnlitMat(MatDir + "/LH_BarBack.mat", new Color(0.07f, 0.08f, 0.11f));
        Material barFill = UnlitMat(MatDir + "/LH_BarFill.mat", new Color(1f, 0.32f, 0.25f));
        MakeFont();
        AssetDatabase.SaveAssets();
        log.AppendLine("materials + font ok");

        // ---------- bullet prefab: glowing, trail, no gravity, never tunnels
        const string bulletPath = "Assets/Bullet.prefab";
        GameObject b = PrefabUtility.LoadPrefabContents(bulletPath);
        var rb = b.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.useGravity = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
        }
        var br = b.GetComponent<MeshRenderer>();
        if (br != null) { br.sharedMaterial = bulletMat; br.shadowCastingMode = ShadowCastingMode.Off; }
        b.transform.localScale = Vector3.one * 0.2f;
        var tr = GetOrAdd<TrailRenderer>(b);
        tr.time = 0.12f;
        tr.minVertexDistance = 0.1f;
        tr.widthMultiplier = 1f;
        tr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.16f), new Keyframe(1f, 0f));
        tr.sharedMaterial = trailMat;
        tr.shadowCastingMode = ShadowCastingMode.Off;
        tr.receiveShadows = false;
        tr.textureMode = LineTextureMode.Stretch;
        tr.numCapVertices = 2;
        tr.startColor = new Color(0.35f, 0.85f, 1f, 1f);
        tr.endColor = new Color(0.35f, 0.85f, 1f, 0f);
        PrefabUtility.SaveAsPrefabAsset(b, bulletPath);
        PrefabUtility.UnloadPrefabContents(b);
        log.AppendLine("bullet prefab ok");

        // ---------- player
        GameObject player = GameObject.Find("Player");
        var pb = player.GetComponent<MyPlayerBehaviour>();
        pb.JumpVelocity = 7f;
        pb.BulletSpeed = 70f;
        GameObject muzzle = Child(player.transform, "Muzzle");
        if (pb.Muzzle == null || pb.Muzzle == muzzle.transform) muzzle.transform.localPosition = new Vector3(0.75f, 0.35f, 1.1f);
        pb.Muzzle = muzzle.transform;
        EditorUtility.SetDirty(pb);
        log.AppendLine("player ok");

        // ---------- camera: post effects + anti-aliasing
        Camera cam = Camera.main;
        var cd = cam.GetComponent<UniversalAdditionalCameraData>();
        if (cd != null)
        {
            cd.renderPostProcessing = true;
            cd.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            EditorUtility.SetDirty(cd);
        }
        var cb = cam.GetComponent<CameraBehavior>();
        if (cb != null) { cb.PolishCamera = true; EditorUtility.SetDirty(cb); }

        // ---------- global post effects (glow for bullets / cells, nicer colours)
        GameObject volGo = GameObject.Find("LH Post FX") ?? new GameObject("LH Post FX");
        var vol = GetOrAdd<Volume>(volGo);
        vol.isGlobal = true;
        vol.priority = 1;
        vol.sharedProfile = MakeProfile();
        EditorUtility.SetDirty(vol);
        log.AppendLine("post fx ok");

        // ---------- forest ambience
        GameObject amb = GameObject.Find("LH Ambience") ?? new GameObject("LH Ambience");
        var src = GetOrAdd<AudioSource>(amb);
        src.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Polish/Resources/LHAudio/ambience.ogg");
        src.loop = true;
        src.playOnAwake = true;
        src.volume = 0.35f;
        src.spatialBlend = 0f;
        EditorUtility.SetDirty(src);

        // ---------- power cells: glow, spin/bob, sparkles, beam, easier pickup
        int items = 0;
        foreach (var item in Object.FindObjectsOfType<ItemBehavior>(true))
        {
            GameObject go = item.gameObject;
            float s = Mathf.Max(0.01f, go.transform.lossyScale.x);
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = cellMat;
            var vis = GetOrAdd<LHItemVisual>(go);
            var trig = go.GetComponents<SphereCollider>().FirstOrDefault(c => c.isTrigger) ?? go.AddComponent<SphereCollider>();
            trig.isTrigger = true;
            trig.radius = 1.7f / s;
            GameObject lgo = Child(go.transform, "Glow Light");
            lgo.transform.localPosition = Vector3.zero;
            var li = GetOrAdd<Light>(lgo);
            li.type = LightType.Point;
            li.color = new Color(0.45f, 1f, 0.4f);
            li.range = 6f;
            li.intensity = 2.5f;
            li.shadows = LightShadows.None;
            vis.GlowLight = li;
            GameObject bm = Child(go.transform, "Light Beam");
            for (int i = bm.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(bm.transform.GetChild(i).gameObject);
            bm.transform.localScale = Vector3.one / s;
            Quad(bm.transform, "Beam A", beamMat, new Vector3(0f, 14f, 0f), new Vector3(1.3f, 28f, 1f), Quaternion.identity);
            Quad(bm.transform, "Beam B", beamMat, new Vector3(0f, 14f, 0f), new Vector3(1.3f, 28f, 1f), Quaternion.Euler(0f, 90f, 0f));
            vis.Beam = bm.transform;
            EditorUtility.SetDirty(go);
            items++;
        }
        log.AppendLine("power cells: " + items);

        // ---------- enemies: hit flash, alert icons, health bar
        int enemies = 0;
        foreach (var e in Object.FindObjectsOfType<EnemyBehavior>(true))
        {
            var vis = GetOrAdd<LHEnemyVisual>(e.gameObject);
            AddHealthBar(e.transform, vis, barBack, barFill);
            EditorUtility.SetDirty(e.gameObject);
            enemies++;
        }
        log.AppendLine("enemies: " + enemies);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Directory.CreateDirectory("Temp");
        File.WriteAllText("Temp/LHSetup.txt", log.ToString());
        Debug.Log("[Polish] Game feel applied.\n" + log);
    }

    public static void AddHealthBar(Transform enemy, LHEnemyVisual vis, Material back, Material fill)
    {
        GameObject hb = Child(enemy, "Health Bar");
        for (int i = hb.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(hb.transform.GetChild(i).gameObject);
        hb.transform.localPosition = new Vector3(0f, 1.9f, 0f);
        hb.transform.localRotation = Quaternion.identity;
        hb.transform.localScale = new Vector3(1.2f, 0.12f, 1f);
        Quad(hb.transform, "Back", back, Vector3.zero, new Vector3(1.08f, 1.7f, 1f), Quaternion.identity);
        GameObject f = Quad(hb.transform, "Fill", fill, new Vector3(0f, 0f, -0.01f), Vector3.one, Quaternion.identity);
        vis.HealthBar = hb.transform;
        vis.HealthFill = f.transform;
        hb.SetActive(false);
    }

    public static VolumeProfile MakeProfile()
    {
        const string path = "Assets/Polish/LH_PostFX.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
        }
        var bloom = Get<Bloom>(profile);
        bloom.threshold.Override(0.95f);
        bloom.intensity.Override(0.75f);
        bloom.scatter.Override(0.62f);
        var tone = Get<Tonemapping>(profile);
        tone.mode.Override(TonemappingMode.Neutral);
        var ca = Get<ColorAdjustments>(profile);
        ca.postExposure.Override(0.1f);
        ca.contrast.Override(14f);
        ca.saturation.Override(12f);
        var vig = Get<Vignette>(profile);
        vig.intensity.Override(0.24f);
        vig.smoothness.Override(0.45f);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    static T Get<T>(VolumeProfile p) where T : VolumeComponent
    {
        if (p.TryGet(out T c)) return c;
        c = p.Add<T>(true);
        c.name = typeof(T).Name;
        c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
        AssetDatabase.AddObjectToAsset(c, p);
        return c;
    }
}
