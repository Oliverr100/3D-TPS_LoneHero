using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// POLISH helper (editor only, read-only for the scene): renders pictures of the map into Temp/Shots
/// and writes terrain facts into Temp/LHTerrain.txt, so the map redesign can be planned and previewed.
/// </summary>
public static class LHCapture
{
    [MenuItem("Tools/Polish/Capture Map Pictures")]
    public static void Capture()
    {
        Directory.CreateDirectory("Temp/Shots");
        var sb = new StringBuilder();
        Terrain terrain = Object.FindObjectOfType<Terrain>();
        if (terrain != null)
        {
            TerrainData d = terrain.terrainData;
            Vector3 p = terrain.transform.position;
            sb.AppendLine("terrain pos=" + p + " size=" + d.size + " heightRes=" + d.heightmapResolution + " alphaRes=" + d.alphamapResolution);
            sb.AppendLine("trees=" + d.treeInstanceCount + " prototypes:");
            for (int i = 0; i < d.treePrototypes.Length; i++)
            {
                int n = 0;
                foreach (var t in d.treeInstances) if (t.prototypeIndex == i) n++;
                sb.AppendLine("  tree[" + i + "] " + (d.treePrototypes[i].prefab ? AssetDatabase.GetAssetPath(d.treePrototypes[i].prefab) : "null") + " x" + n);
            }
            for (int i = 0; i < d.detailPrototypes.Length; i++)
            {
                var dp = d.detailPrototypes[i];
                sb.AppendLine("  detail[" + i + "] " + (dp.prototype ? AssetDatabase.GetAssetPath(dp.prototype) : dp.prototypeTexture ? AssetDatabase.GetAssetPath(dp.prototypeTexture) : "null"));
            }
            for (int i = 0; i < d.terrainLayers.Length; i++)
                sb.AppendLine("  layer[" + i + "] " + (d.terrainLayers[i] ? AssetDatabase.GetAssetPath(d.terrainLayers[i]) : "null"));

            // height grid (every 25 m) so the layout can be planned
            sb.AppendLine("height grid (x across, z down; world coords):");
            for (float z = p.z + d.size.z; z >= p.z; z -= 25f)
            {
                var row = new StringBuilder(((int)z).ToString().PadLeft(5) + ": ");
                for (float x = p.x; x <= p.x + d.size.x; x += 25f)
                    row.Append(((int)terrain.SampleHeight(new Vector3(x, 0, z))).ToString().PadLeft(4));
                sb.AppendLine(row.ToString());
            }

            // top-down picture of the whole terrain
            Vector3 c = p + d.size * 0.5f;
            Shot("map_top", new Vector3(c.x, p.y + d.size.y + 300f, c.z), Quaternion.Euler(90, 0, 0), true, Mathf.Max(d.size.x, d.size.z) * 0.5f, 2048, 2048);
        }

        GameObject player = GameObject.Find("Player");
        if (player != null)
        {
            Transform t = player.transform;
            // roughly what the game camera sees at the start, plus a high overview of the play area
            Shot("start_view", t.TransformPoint(new Vector3(0f, 1.2f, -2.6f)), t.rotation, false, 0, 1600, 900);
            Shot("overview", t.position + new Vector3(-60f, 70f, -60f), Quaternion.LookRotation(new Vector3(60f, -55f, 60f)), false, 0, 1600, 900);
            sb.AppendLine("player=" + t.position + " ground under player=" + (terrain ? terrain.SampleHeight(t.position) : 0));
        }
        foreach (var item in Object.FindObjectsOfType<ItemBehavior>())
            sb.AppendLine("item " + item.name + " " + item.transform.position + " ground=" + (terrain ? terrain.SampleHeight(item.transform.position) : 0));

        File.WriteAllText("Temp/LHTerrain.txt", sb.ToString());
        Debug.Log("[Polish] Map pictures written to Temp/Shots, facts to Temp/LHTerrain.txt");
    }


    [MenuItem("Tools/Polish/Capture Look Pictures")]
    public static void CaptureLook()
    {
        Directory.CreateDirectory("Temp/Shots");
        Terrain terrain = Object.FindObjectOfType<Terrain>();
        GameObject player = GameObject.Find("Player");
        if (player != null)
        {
            Transform t = player.transform;
            // over-the-shoulder like the game camera
            Quaternion rot = Quaternion.Euler(8f, t.eulerAngles.y, 0f);
            Vector3 pivot = t.position + new Vector3(0f, 1.05f, 0f);
            Shot("look_start", pivot + rot * new Vector3(0.85f, 0f, -4.3f), rot, false, 0, 1600, 900);
            // close-up of the hero from the front
            Shot("look_hero", t.position + t.forward * 4.2f + Vector3.up * 0.6f, Quaternion.LookRotation(-t.forward + Vector3.down * 0.05f), false, 0, 900, 900);
        }
        foreach (Transform s in FindAll("Shrine - "))
            ShotAt("look_" + s.name.Replace("Shrine - ", "").Replace(" ", "_").ToLower(), s.GetComponentInChildren<Renderer>() != null ? Center(s) : s.position, 15f, 7f);
        GameObject gate = GameObject.Find("Exit Gate");
        if (gate != null) ShotAt("look_gate", gate.transform.position + Vector3.up * 2f, 18f, 6f, 0f);
        var drone = GameObject.Find("Enemy");
        if (drone != null) Shot("look_drone", drone.transform.position + drone.transform.forward * 4f + Vector3.up * 0.4f, Quaternion.LookRotation(-drone.transform.forward), false, 0, 900, 900);
        if (terrain != null)
        {
            TerrainData d = terrain.terrainData;
            Vector3 p = terrain.transform.position;
            Vector3 c = p + d.size * 0.5f;
            Shot("look_map_top", new Vector3(c.x, p.y + d.size.y + 300f, c.z), Quaternion.Euler(90, 0, 0), true, Mathf.Max(d.size.x, d.size.z) * 0.5f, 1600, 1600);
        }
        Debug.Log("[Polish] Look pictures written to Temp/Shots");
    }

    static System.Collections.Generic.List<Transform> FindAll(string prefix)
    {
        var list = new System.Collections.Generic.List<Transform>();
        foreach (var t in Object.FindObjectsOfType<Transform>())
            if (t.name.StartsWith(prefix)) list.Add(t);
        return list;
    }

    static Vector3 Center(Transform t)
    {
        Bounds b = new Bounds(t.position, Vector3.zero);
        bool first = true;
        foreach (var r in t.GetComponentsInChildren<Renderer>())
        {
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
        }
        return b.center;
    }

    static void ShotAt(string name, Vector3 target, float dist, float height, float yaw = 200f)
    {
        Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        Vector3 pos = target - dir * dist + Vector3.up * height;
        Shot(name, pos, Quaternion.LookRotation(target - pos), false, 0, 1600, 900);
    }

    public static void Shot(string name, Vector3 pos, Quaternion rot, bool ortho, float orthoSize, int w, int h)
    {
        var go = new GameObject("PolishCaptureCam") { hideFlags = HideFlags.HideAndDontSave };
        var cam = go.AddComponent<Camera>();
        Camera main = Camera.main;
        if (main != null) cam.CopyFrom(main);
        cam.transform.SetPositionAndRotation(pos, rot);
        cam.orthographic = ortho;
        if (ortho) cam.orthographicSize = orthoSize;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 3000f;
        cam.aspect = (float)w / h;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        File.WriteAllBytes("Temp/Shots/" + name + ".png", tex.EncodeToPNG());
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(go);
    }
}
