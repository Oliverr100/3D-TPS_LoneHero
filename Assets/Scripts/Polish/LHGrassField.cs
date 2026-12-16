using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// POLISH: thousands of swaying grass clumps on the terrain, drawn with GPU instancing.
/// Places grass where the terrain is painted with grass (not on paths or cliffs, not inside buildings),
/// and only draws the patches near the camera. The grass look comes from the LH/StylizedGrass shader.
/// </summary>
public class LHGrassField : MonoBehaviour
{
    public Terrain TargetTerrain;
    public Material GrassMaterial;
    [Tooltip("Terrain layers that count as grass (index in the terrain's layer list)")]
    public int[] GrassLayers = { 0 };
    [Tooltip("Clumps per square metre where the ground is fully grass")]
    public float Density = 1.7f;
    public float MaxSlope = 30f;
    public float ClumpHeight = 0.55f;
    public float DrawDistance = 52f;
    public float LowQualityDrawDistance = 30f;
    public int Seed = 12345;
    public float ChunkSize = 16f;

    private class Chunk
    {
        public Bounds bounds;
        public Matrix4x4[] matrices;
    }

    private readonly List<Chunk> _chunks = new List<Chunk>();
    private Mesh _mesh;
    private readonly Plane[] _planes = new Plane[6];
    private Material _mat;
    public int Count { get; private set; }

    void Start()
    {
        if (TargetTerrain == null) TargetTerrain = Terrain.activeTerrain;
        if (TargetTerrain == null || GrassMaterial == null) { enabled = false; return; }
        _mat = new Material(GrassMaterial) { enableInstancing = true };
        _mesh = BuildClumpMesh(Seed);
        Scatter();
    }

    void OnDestroy()
    {
        if (_mat != null) Destroy(_mat);
        if (_mesh != null) Destroy(_mesh);
    }

    private static Mesh BuildClumpMesh(int seed)
    {
        var rng = new System.Random(seed);
        float R() => (float)rng.NextDouble();
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        int blades = 9;
        for (int b = 0; b < blades; b++)
        {
            float ang = R() * Mathf.PI * 2f;
            float rad = Mathf.Sqrt(R()) * 0.28f;
            Vector3 root = new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
            float yaw = R() * Mathf.PI * 2f;
            Vector3 side = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            Vector3 lean = new Vector3(-side.z, 0f, side.x) * (0.15f + R() * 0.25f) + root.normalized * 0.12f;
            float h = 0.65f + R() * 0.55f;
            float w = 0.045f + R() * 0.03f;
            int i0 = verts.Count;
            // root left/right, middle left/right, tip
            verts.Add(root - side * w);
            verts.Add(root + side * w);
            Vector3 mid = root + Vector3.up * h * 0.55f + lean * h * 0.35f;
            verts.Add(mid - side * w * 0.7f);
            verts.Add(mid + side * w * 0.7f);
            verts.Add(root + Vector3.up * h + lean * h);
            uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
            uvs.Add(new Vector2(0f, 0.55f)); uvs.Add(new Vector2(1f, 0.55f));
            uvs.Add(new Vector2(0.5f, 1f));
            tris.AddRange(new[] { i0, i0 + 2, i0 + 1, i0 + 1, i0 + 2, i0 + 3, i0 + 2, i0 + 4, i0 + 3 });
        }
        var m = new Mesh { name = "LH grass clump" };
        m.SetVertices(verts);
        m.SetUVs(0, uvs);
        m.SetTriangles(tris, 0);
        var normals = new Vector3[verts.Count];
        for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
        m.normals = normals;
        m.bounds = new Bounds(new Vector3(0f, 0.6f, 0f), new Vector3(2f, 1.6f, 2f));
        return m;
    }

    private void Scatter()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        TerrainData td = TargetTerrain.terrainData;
        Vector3 origin = TargetTerrain.transform.position;
        Vector3 size = td.size;
        int aw = td.alphamapWidth, ah = td.alphamapHeight, layers = td.alphamapLayers;
        float[,,] alpha = td.GetAlphamaps(0, 0, aw, ah);
        int hr = td.heightmapResolution;
        float[,] heights = td.GetHeights(0, 0, hr, hr);
        float cellX = size.x / (hr - 1), cellZ = size.z / (hr - 1);
        var rng = new System.Random(Seed);
        float R() => (float)rng.NextDouble();

        // fast height / normal lookups from the height array (the Terrain API calls were very slow here)
        float H(int x, int z) => heights[Mathf.Clamp(z, 0, hr - 1), Mathf.Clamp(x, 0, hr - 1)] * size.y;
        float HeightAt(float lx, float lz)
        {
            float fx = lx / cellX, fz = lz / cellZ;
            int x0 = Mathf.Clamp((int)fx, 0, hr - 2), z0 = Mathf.Clamp((int)fz, 0, hr - 2);
            float tx = fx - x0, tz = fz - z0;
            float a = Mathf.Lerp(H(x0, z0), H(x0 + 1, z0), tx);
            float b = Mathf.Lerp(H(x0, z0 + 1), H(x0 + 1, z0 + 1), tx);
            return Mathf.Lerp(a, b, tz);
        }
        Vector3 NormalAt(float lx, float lz)
        {
            int x = Mathf.Clamp(Mathf.RoundToInt(lx / cellX), 1, hr - 2), z = Mathf.Clamp(Mathf.RoundToInt(lz / cellZ), 1, hr - 2);
            float dx = (H(x + 1, z) - H(x - 1, z)) / (2f * cellX);
            float dz = (H(x, z + 1) - H(x, z - 1)) / (2f * cellZ);
            return new Vector3(-dx, 1f, -dz).normalized;
        }

        int cx = Mathf.CeilToInt(size.x / ChunkSize), cz = Mathf.CeilToInt(size.z / ChunkSize);
        var lists = new List<Matrix4x4>[cx * cz];
        float cell = 1f / Mathf.Sqrt(Mathf.Max(0.05f, Density));
        float minUp = Mathf.Cos(MaxSlope * Mathf.Deg2Rad);
        int blockMask = 1; // Default layer: buildings, props, drones, items
        long checkTicks = 0;
        var checkWatch = new System.Diagnostics.Stopwatch();
        for (float z = cell * 0.5f; z < size.z; z += cell)
        {
            for (float x = cell * 0.5f; x < size.x; x += cell)
            {
                float px = Mathf.Clamp(x + (R() - 0.5f) * cell, 0f, size.x - 0.01f);
                float pz = Mathf.Clamp(z + (R() - 0.5f) * cell, 0f, size.z - 0.01f);
                int ax = Mathf.Clamp((int)(px / size.x * aw), 0, aw - 1), az = Mathf.Clamp((int)(pz / size.z * ah), 0, ah - 1);
                float grass = 0f;
                foreach (int l in GrassLayers) if (l >= 0 && l < layers) grass += alpha[az, ax, l];
                if (R() > grass * grass) continue;
                Vector3 n = NormalAt(px, pz);
                if (n.y < minUp) continue;
                Vector3 p = new Vector3(origin.x + px, origin.y + HeightAt(px, pz), origin.z + pz);
                checkWatch.Start();
                bool blocked = Physics.CheckSphere(p + Vector3.up * 0.6f, 0.55f, blockMask, QueryTriggerInteraction.Ignore);
                checkWatch.Stop();
                if (blocked) continue;
                Quaternion rot = Quaternion.FromToRotation(Vector3.up, Vector3.Lerp(Vector3.up, n, 0.5f)) * Quaternion.Euler(0f, R() * 360f, 0f);
                float s = ClumpHeight * (0.7f + R() * 0.6f) * Mathf.Lerp(0.75f, 1.1f, grass);
                Vector3 scale = new Vector3(s * (0.9f + R() * 0.4f), s, s * (0.9f + R() * 0.4f));
                int ci = Mathf.Min(cx - 1, (int)(px / ChunkSize)) + Mathf.Min(cz - 1, (int)(pz / ChunkSize)) * cx;
                if (lists[ci] == null) lists[ci] = new List<Matrix4x4>();
                lists[ci].Add(Matrix4x4.TRS(p, rot, scale));
            }
        }
        checkTicks = checkWatch.ElapsedMilliseconds;
        Count = 0;
        for (int i = 0; i < lists.Length; i++)
        {
            if (lists[i] == null || lists[i].Count == 0) continue;
            // split into pieces of at most 1023 (the instancing limit)
            for (int start = 0; start < lists[i].Count; start += 1023)
            {
                int n = Mathf.Min(1023, lists[i].Count - start);
                var arr = lists[i].GetRange(start, n).ToArray();
                Bounds b = new Bounds(arr[0].GetColumn(3), Vector3.one);
                foreach (var m in arr) b.Encapsulate(m.GetColumn(3));
                b.Expand(new Vector3(2f, 2f, 2f));
                _chunks.Add(new Chunk { bounds = b, matrices = arr });
                Count += n;
            }
        }
        Debug.Log("[Polish] grass: " + Count + " clumps in " + _chunks.Count + " patches, " + watch.ElapsedMilliseconds + " ms (collision checks " + checkTicks + " ms)");
    }

    void Update()
    {
        Camera cam = Camera.main;
        if (cam == null || _mat == null) return;
        float maxDist = LHGraphicsQuality.IsHigh ? DrawDistance : LowQualityDrawDistance;
        _mat.SetFloat("_FadeEnd", maxDist);
        _mat.SetFloat("_FadeStart", maxDist * 0.72f);
        GeometryUtility.CalculateFrustumPlanes(cam, _planes);
        Vector3 cp = cam.transform.position;
        float reach = maxDist + ChunkSize;
        foreach (var c in _chunks)
        {
            if ((c.bounds.ClosestPoint(cp) - cp).sqrMagnitude > reach * reach) continue;
            if (!GeometryUtility.TestPlanesAABB(_planes, c.bounds)) continue;
            Graphics.DrawMeshInstanced(_mesh, 0, _mat, c.matrices, c.matrices.Length, null, ShadowCastingMode.Off, true, gameObject.layer);
        }
    }
}
