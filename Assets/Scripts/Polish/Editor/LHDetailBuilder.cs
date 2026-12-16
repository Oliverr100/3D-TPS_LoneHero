using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using static LHPolishUtil;

/// <summary>
/// POLISH (editor only): the "detail pass" of the new look, run by Tools > Polish > 2 - Build New Look.
/// - terrain: sharper textures with normal maps, rock on steep slopes, flower meadows, smoother hills
/// - oak and poplar trees mixed into the firs
/// - low-poly rocks, path pebbles and bushes
/// - swaying grass (LHGrassField), drifting cloud shadows, floating pollen and leaves
/// The old terrain textures / paint are saved in Assets/Polish/Backup so Use Old Look can put them back.
/// </summary>
public static class LHDetailBuilder
{
    const string CT = "Assets/Cartoon_Texture_Pack/";
    const string NatureDir = "Assets/Polish/Models/Nature/";

    static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

    public static void Build(LHLookState st, Transform mapRoot, Terrain terrain, List<Vector4> clearings, List<LHLookState.TreeRec> newTrees, StringBuilder log)
    {
        TerrainData td = terrain.terrainData;
        Vector3 tp = terrain.transform.position;
        Vector3 size = td.size;
        var rng = new System.Random(4242);
        float R() => (float)rng.NextDouble();
        bool InClearing(float x, float z, float extra)
        {
            foreach (var c in clearings)
                if ((new Vector2(x - c.x, z - c.y)).sqrMagnitude < (c.z + extra) * (c.z + extra)) return true;
            return false;
        }

        // ---------------- remember the old terrain look
        EnsureFolder("Assets/Polish/Backup");
        EnsureFolder("Assets/Polish/Terrain");
        st.OldTerrainLayers = td.terrainLayers;
        st.OldPixelError = terrain.heightmapPixelError;
        st.OldDrawInstanced = terrain.drawInstanced;
        st.OldTreePrefabs = td.treePrototypes.Select(p => p.prefab).ToArray();
        int aw = td.alphamapWidth, ah = td.alphamapHeight;
        float[,,] old = td.GetAlphamaps(0, 0, aw, ah);
        st.OldAlphaPath = "Assets/Polish/Backup/terrain_paint_original.bytes";
        SaveAlpha(st.OldAlphaPath, old);
        int oldLayers = old.GetLength(2);

        // how much is the old third layer (volcanic rock) actually used?
        float volcanicUse = 0f;
        if (oldLayers > 2)
        {
            int n = 0;
            for (int y = 0; y < ah; y += 2) for (int x = 0; x < aw; x += 2) { if (old[y, x, 2] > 0.3f) volcanicUse++; n++; }
            volcanicUse /= n;
        }
        bool keepVolcanic = volcanicUse > 0.005f;
        log.AppendLine("old terrain layers=" + oldLayers + " volcanic use=" + (volcanicUse * 100f).ToString("0.0") + "%");

        // ---------------- new terrain layers (normal maps, bigger tiles = less repetition, sharper up close)
        var layers = new List<TerrainLayer>
        {
            MakeLayer("LH_Grass", CT + "GRASS/GRASS_Dense/GRASS_Dense_Tint_01/Textures/Grass_Dense_Tint_01_Base_Basecolor_A.png",
                      CT + "GRASS/GRASS_Dense/GRASS_Dense_Tint_01/Textures/Grass_Dense_Tint_01_Base_Normal.png", 5f, 0f, 0.8f),
            MakeLayer("LH_Dirt", CT + "DIRT/Dirt_Path/Textures/Dirt_Path_Basecolor.png",
                      CT + "DIRT/Dirt_Path/Textures/Dirt_Path_Normal.png", 4.5f, 0.05f, 1f),
            MakeLayer("LH_Cliff", CT + "ROCKS/ROCKS_Cliff/Textures/Rocks_Cliff_A_Basecolor_A.png",
                      CT + "ROCKS/ROCKS_Cliff/Textures/Rocks_Cliff_A_Normal.png", 7f, 0.08f, 1f),
            MakeLayer("LH_Meadow", CT + "GRASS/GRASS_Flower/GRASS_Flower_Tint_01/Texture/Grass_Flower_Tint_01_FlowerYellow_A_Basecolor.png",
                      CT + "GRASS/GRASS_Flower/GRASS_Flower_Tint_01/Texture/Grass_Flower_Tint_01_FlowerYellow_A_Normal.png", 5f, 0f, 0.8f),
        };
        layers.Add(MakeLayer("LH_RockyGrass", CT + "GRASS/GRASS_Flower/GRASS_Flower_Tint_01/Texture/Grass_Flower_Tint_01_Rocks_Basecolor.png",
                             CT + "GRASS/GRASS_Flower/GRASS_Flower_Tint_01/Texture/Grass_Flower_Tint_01_Rocks_Normal.png", 5f, 0f, 0.9f));
        if (keepVolcanic)
            layers.Add(MakeLayer("LH_Volcanic", CT + "ROCKS/ROCKS_Volcanic/Textures/Rock_Volcanic_A_Basecolor.png",
                                 CT + "ROCKS/ROCKS_Volcanic/Textures/Rock_Volcanic_A_Normal.png", 5f, 0.05f, 1f));
        const int G = 0, D = 1, C = 2, M = 3, K = 4, V = 5;
        int L = layers.Count;
        // the cliff texture is very light; tone it down a little so hillsides do not look washed out
        layers[C].diffuseRemapMin = Vector4.zero;
        layers[C].diffuseRemapMax = new Vector4(0.74f, 0.76f, 0.72f, 1f);
        EditorUtility.SetDirty(layers[C]);

        // ---------------- repaint: cliffs on steep slopes, meadows in flat open patches, paths untouched
        var paint = new float[ah, aw, L];
        float cliffArea = 0f, meadowArea = 0f;
        for (int y = 0; y < ah; y++)
        {
            for (int x = 0; x < aw; x++)
            {
                float u = (x + 0.5f) / aw, v = (y + 0.5f) / ah;
                float g0 = old[y, x, 0];
                float d = oldLayers > 1 ? old[y, x, 1] : 0f;
                float r = oldLayers > 2 ? old[y, x, 2] : 0f;
                float extra = 0f;
                for (int k = 3; k < oldLayers; k++) extra += old[y, x, k];
                float steep = td.GetSteepness(u, v);
                float nx = u * size.x, nz = v * size.z;
                float breakup = Mathf.PerlinNoise(nx * 0.05f + 3.7f, nz * 0.05f + 9.2f);
                // the steepest parts become rock (broken up so it is not one grey wall), medium slopes get stony grass
                float rockShare = Smooth(33f, 46f, steep) * Mathf.Lerp(0.5f, 1f, breakup) * (1f - d);
                float stonyShare = Smooth(20f, 32f, steep) * (1f - rockShare) * 0.85f * (1f - d);
                float noise = Mathf.PerlinNoise(nx * 0.022f + 11.3f, nz * 0.022f + 7.1f) * 0.7f + Mathf.PerlinNoise(nx * 0.08f, nz * 0.08f) * 0.3f;
                float meadowMask = Smooth(0.52f, 0.66f, noise) * (1f - Smooth(14f, 24f, steep));
                float grassBase = g0 + extra;
                float grassTotal = grassBase * (1f - rockShare - stonyShare);
                float meadow = grassTotal * meadowMask * 0.9f;
                paint[y, x, G] = grassTotal - meadow;
                paint[y, x, D] = d;
                paint[y, x, C] = grassBase * rockShare + (keepVolcanic ? r * rockShare : r);
                paint[y, x, M] = meadow;
                paint[y, x, K] = grassBase * stonyShare;
                if (keepVolcanic) paint[y, x, V] = r * (1f - rockShare);
                float sum = 0f;
                for (int k = 0; k < L; k++) sum += paint[y, x, k];
                if (sum <= 1e-5f) { paint[y, x, G] = 1f; sum = 1f; }
                for (int k = 0; k < L; k++) paint[y, x, k] /= sum;
                cliffArea += paint[y, x, C];
                meadowArea += paint[y, x, M];
            }
        }
        st.NewTerrainLayers = layers.ToArray();
        st.NewAlphaPath = "Assets/Polish/Backup/terrain_paint_new.bytes";
        SaveAlpha(st.NewAlphaPath, paint);
        log.AppendLine("terrain repainted: cliff " + (100f * cliffArea / (aw * ah)).ToString("0.0") + "%, meadow " + (100f * meadowArea / (aw * ah)).ToString("0.0") + "%");

        float Weight(float wx, float wz, int layer)
        {
            int x = Mathf.Clamp((int)((wx - tp.x) / size.x * aw), 0, aw - 1);
            int y = Mathf.Clamp((int)((wz - tp.z) / size.z * ah), 0, ah - 1);
            return paint[y, x, layer];
        }
        float Steep(float wx, float wz) => td.GetSteepness((wx - tp.x) / size.x, (wz - tp.z) / size.z);
        float Height(float wx, float wz) => terrain.SampleHeight(new Vector3(wx, 0f, wz)) + tp.y;
        bool NearPath(float wx, float wz, float radius)
        {
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                if (Weight(wx + Mathf.Cos(a) * radius, wz + Mathf.Sin(a) * radius, D) > 0.2f) return true;
            }
            return Weight(wx, wz, D) > 0.2f;
        }

        // ---------------- more kinds of trees: oak and poplar among the firs
        var protos = st.OldTreePrefabs.ToList();
        var oak = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Darth_Artisan/Free_Trees/Prefabs/Oak_Tree.prefab");
        var poplar = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Darth_Artisan/Free_Trees/Prefabs/Poplar_Tree.prefab");
        int oakIdx = -1, poplarIdx = -1;
        if (oak != null) { oakIdx = protos.Count; protos.Add(oak); }
        if (poplar != null) { poplarIdx = protos.Count; protos.Add(poplar); }
        st.NewTreePrefabs = protos.ToArray();
        var treePos = newTrees.Select(t => new Vector2(t.position.x * size.x + tp.x, t.position.z * size.z + tp.z)).ToList();
        bool NearTree(float x, float z, float r) => treePos.Any(p => (p - new Vector2(x, z)).sqrMagnitude < r * r);
        int added = 0;
        for (int tries = 0; tries < 6000 && added < 55 && (oakIdx >= 0 || poplarIdx >= 0); tries++)
        {
            float x = tp.x + 8f + R() * (size.x - 16f), z = tp.z + 8f + R() * (size.z - 16f);
            if (Weight(x, z, G) + Weight(x, z, M) < 0.75f || Steep(x, z) > 20f) continue;
            if (InClearing(x, z, 5f) || NearPath(x, z, 5f) || NearTree(x, z, 5.5f)) continue;
            int proto = (R() < 0.55f && oakIdx >= 0) || poplarIdx < 0 ? oakIdx : poplarIdx;
            float s = 0.85f + R() * 0.5f;
            newTrees.Add(new LHLookState.TreeRec
            {
                position = new Vector3((x - tp.x) / size.x, 0f, (z - tp.z) / size.z),
                widthScale = s * (0.9f + R() * 0.2f), heightScale = s, rotation = R() * Mathf.PI * 2f,
                color = Color.white, lightmapColor = Color.white, prototypeIndex = proto
            });
            treePos.Add(new Vector2(x, z));
            added++;
        }
        log.AppendLine("trees added: " + added + " (oak / poplar)");

        // ---------------- rocks, pebbles and bushes
        Transform nature = Child(mapRoot, "Nature (rocks, bushes)").transform;
        Material rockA = LitMat(MatDir + "/LH_Rock.mat", new Color(0.56f, 0.57f, 0.6f), null, null, 0.12f);
        Material rockB = LitMat(MatDir + "/LH_RockDark.mat", new Color(0.43f, 0.44f, 0.47f), null, null, 0.1f);
        Material rockWarm = LitMat(MatDir + "/LH_RockWarm.mat", new Color(0.6f, 0.55f, 0.5f), null, null, 0.1f);
        Material bushA = LitMat(MatDir + "/LH_Bush.mat", new Color(0.24f, 0.46f, 0.17f), null, null, 0.05f);
        Material bushB = LitMat(MatDir + "/LH_BushLight.mat", new Color(0.36f, 0.56f, 0.21f), null, null, 0.05f);
        Mesh[] rocks = Enumerable.Range(0, 6).Select(i => LoadMesh(NatureDir + "rock_" + i + ".obj")).Where(m => m != null).ToArray();
        Mesh[] bushes = Enumerable.Range(0, 3).Select(i => LoadMesh(NatureDir + "bush_" + i + ".obj")).Where(m => m != null).ToArray();
        int bigRocks = 0, pebbles = 0, bushCount = 0;
        Transform rockRoot = Child(nature, "Boulders").transform;
        for (int tries = 0; tries < 8000 && bigRocks < 75 && rocks.Length > 0; tries++)
        {
            float x = tp.x + 5f + R() * (size.x - 10f), z = tp.z + 5f + R() * (size.z - 10f);
            float s = Steep(x, z);
            if (s < 10f || s > 45f) continue;
            if (InClearing(x, z, 2f) || NearPath(x, z, 2.5f)) continue;
            float sc = 0.8f + R() * R() * 2.2f;
            Place(rockRoot, rocks[rng.Next(rocks.Length)], R() < 0.5f ? rockA : rockB, x, z, sc, Height, td, tp, size, sc > 1.3f, R);
            bigRocks++;
        }
        Transform pebbleRoot = Child(nature, "Path Pebbles").transform;
        for (int tries = 0; tries < 20000 && pebbles < 160 && rocks.Length > 0; tries++)
        {
            float x = tp.x + 5f + R() * (size.x - 10f), z = tp.z + 5f + R() * (size.z - 10f);
            float d = Weight(x, z, D);
            if (d < 0.2f || d > 0.6f) continue;
            if (InClearing(x, z, 0f)) continue;
            float sc = 0.15f + R() * 0.35f;
            Place(pebbleRoot, rocks[rng.Next(rocks.Length)], R() < 0.6f ? rockWarm : rockA, x, z, sc, Height, td, tp, size, false, R);
            pebbles++;
        }
        Transform bushRoot = Child(nature, "Bushes").transform;
        for (int tries = 0; tries < 8000 && bushCount < 120 && bushes.Length > 0 && treePos.Count > 0; tries++)
        {
            Vector2 t = treePos[rng.Next(treePos.Count)];
            float a = R() * Mathf.PI * 2f, dist = 2.2f + R() * 2.5f;
            float x = t.x + Mathf.Cos(a) * dist, z = t.y + Mathf.Sin(a) * dist;
            if (x < tp.x + 3f || z < tp.z + 3f || x > tp.x + size.x - 3f || z > tp.z + size.z - 3f) continue;
            if (Steep(x, z) > 28f || InClearing(x, z, 1f) || NearPath(x, z, 1.8f)) continue;
            float sc = 0.7f + R() * 0.9f;
            Place(bushRoot, bushes[rng.Next(bushes.Length)], R() < 0.5f ? bushA : bushB, x, z, sc, Height, td, tp, size, false, R, 0.05f);
            bushCount++;
        }
        log.AppendLine("boulders " + bigRocks + ", pebbles " + pebbles + ", bushes " + bushCount);

        // ---------------- grass
        var grassShader = Shader.Find("LH/StylizedGrass");
        if (grassShader != null)
        {
            string gp = MatDir + "/LH_Grass.mat";
            var gm = AssetDatabase.LoadAssetAtPath<Material>(gp);
            if (gm == null) { gm = new Material(grassShader); AssetDatabase.CreateAsset(gm, gp); }
            gm.shader = grassShader;
            gm.enableInstancing = true;
            gm.SetColor("_BaseColor", new Color(0.11f, 0.24f, 0.08f));
            gm.SetColor("_TipColor", new Color(0.46f, 0.70f, 0.25f));
            gm.SetColor("_DryColor", new Color(0.74f, 0.70f, 0.34f));
            EditorUtility.SetDirty(gm);
            var go = Child(mapRoot, "Grass (instanced)");
            var gf = go.GetComponent<LHGrassField>();
            if (gf == null) gf = go.AddComponent<LHGrassField>();
            gf.TargetTerrain = terrain;
            gf.GrassMaterial = gm;
            gf.GrassLayers = new[] { G, M, K };
            gf.Density = 1.7f;
            log.AppendLine("grass field ready");
        }
        else log.AppendLine("WARNING: grass shader LH/StylizedGrass not found");

        // ---------------- sky life: cloud shadows, pollen, leaves
        var cookie = Tex("Assets/Polish/Textures/cloud_shadows.png", false, true);
        var cs = Child(mapRoot, "Cloud Shadows");
        var csc = cs.GetComponent<LHCloudShadows>();
        if (csc == null) csc = cs.AddComponent<LHCloudShadows>();
        csc.Cookie = cookie;
        var leafTex = Tex("Assets/Polish/Textures/fx_leaf.png");
        Material leafMat = ParticleMat(MatDir + "/LH_Leaf.mat", leafTex, false, Color.white);
        Material pollenMat = AssetDatabase.LoadAssetAtPath<Material>(FxDir + "/fx_add_soft.mat");
        var am = Child(mapRoot, "Ambient Pollen and Leaves");
        var amc = am.GetComponent<LHAmbientMotes>();
        if (amc == null) amc = am.AddComponent<LHAmbientMotes>();
        amc.PollenMaterial = pollenMat;
        amc.LeafMaterial = leafMat;

        st.DetailBuilt = true;
        AssetDatabase.SaveAssets();
    }

    static void Place(Transform parent, Mesh mesh, Material mat, float x, float z, float scale, System.Func<float, float, float> height,
                      TerrainData td, Vector3 tp, Vector3 size, bool collider, System.Func<float> R, float sinkFactor = 0.22f)
    {
        var go = new GameObject(mesh.name);
        go.transform.SetParent(parent, false);
        Vector3 n = td.GetInterpolatedNormal((x - tp.x) / size.x, (z - tp.z) / size.z);
        go.transform.position = new Vector3(x, height(x, z) - scale * sinkFactor * mesh.bounds.size.y, z);
        go.transform.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.Lerp(Vector3.up, n, 0.6f)) * Quaternion.Euler(0f, R() * 360f, 0f);
        go.transform.localScale = new Vector3(scale * (0.85f + R() * 0.3f), scale * (0.85f + R() * 0.3f), scale * (0.85f + R() * 0.3f));
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        if (scale < 0.6f) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    static Mesh LoadMesh(string path)
    {
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault();
    }

    static TerrainLayer MakeLayer(string name, string diffuse, string normal, float tile, float smoothness, float normalScale)
    {
        string path = "Assets/Polish/Terrain/" + name + ".terrainlayer";
        var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
        if (l == null)
        {
            l = new TerrainLayer();
            AssetDatabase.CreateAsset(l, path);
        }
        l.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(diffuse);
        if (l.diffuseTexture == null) Debug.LogWarning("[Polish] Missing terrain texture " + diffuse);
        Texture2D nrm = null;
        if (!string.IsNullOrEmpty(normal) && File.Exists(normal))
        {
            var ti = AssetImporter.GetAtPath(normal) as TextureImporter;
            if (ti != null && ti.textureType != TextureImporterType.NormalMap)
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.SaveAndReimport();
            }
            nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(normal);
        }
        l.normalMapTexture = nrm;
        l.normalScale = normalScale;
        l.tileSize = new Vector2(tile, tile);
        l.tileOffset = Vector2.zero;
        l.smoothness = smoothness;
        l.metallic = 0f;
        EditorUtility.SetDirty(l);
        return l;
    }

    public static void SaveAlpha(string path, float[,,] a)
    {
        int h = a.GetLength(0), w = a.GetLength(1), l = a.GetLength(2);
        using (var bw = new BinaryWriter(File.Open(path, FileMode.Create)))
        {
            bw.Write(h); bw.Write(w); bw.Write(l);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) for (int k = 0; k < l; k++) bw.Write(a[y, x, k]);
        }
    }

    public static float[,,] LoadAlpha(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        using (var br = new BinaryReader(File.OpenRead(path)))
        {
            int h = br.ReadInt32(), w = br.ReadInt32(), l = br.ReadInt32();
            var a = new float[h, w, l];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) for (int k = 0; k < l; k++) a[y, x, k] = br.ReadSingle();
            return a;
        }
    }
}
