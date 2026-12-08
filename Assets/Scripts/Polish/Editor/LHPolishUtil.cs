using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TextCore.LowLevel;

/// <summary>POLISH (editor only): shared helpers for the Lone Hero polish builders.</summary>
public static class LHPolishUtil
{
    public const string Root = "Assets/Polish";
    public const string FxDir = "Assets/Polish/Resources/LHFx";
    public const string MatDir = "Assets/Polish/Materials";

    public static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    public static Texture2D Tex(string path, bool clamp = true, bool mips = true, FilterMode filter = FilterMode.Bilinear)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti != null)
        {
            bool changed = false;
            if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
            var wrap = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            if (ti.wrapMode != wrap) { ti.wrapMode = wrap; changed = true; }
            if (ti.mipmapEnabled != mips) { ti.mipmapEnabled = mips; changed = true; }
            if (ti.filterMode != filter) { ti.filterMode = filter; changed = true; }
            if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
            if (changed) ti.SaveAndReimport();
        }
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (t == null) Debug.LogError("[Polish] Missing texture " + path);
        return t;
    }

    public static Material SaveMat(Material m, string path)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            existing.shader = m.shader;
            existing.CopyPropertiesFromMaterial(m);
            existing.shaderKeywords = m.shaderKeywords;
            existing.renderQueue = m.renderQueue;
            existing.SetOverrideTag("RenderType", m.GetTag("RenderType", false));
            EditorUtility.SetDirty(existing);
            return existing;
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    /// <summary>URP particle material. additive = glowing (adds light), otherwise normal see-through.</summary>
    public static Material ParticleMat(string path, Texture2D tex, bool additive, Color tint)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        var m = new Material(sh);
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", additive ? 2f : 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        m.SetFloat("_ZWrite", 0f);
        if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        m.DisableKeyword("_ALPHAMODULATE_ON");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        return SaveMat(m, path);
    }

    /// <summary>URP Lit material, optionally glowing.</summary>
    public static Material LitMat(string path, Color color, Texture2D tex = null, Color? emission = null, float smoothness = 0.3f)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", color);
        if (tex != null) m.SetTexture("_BaseMap", tex);
        m.SetFloat("_Smoothness", smoothness);
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission.Value);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        return SaveMat(m, path);
    }

    public static Material UnlitMat(string path, Color color)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m.SetColor("_BaseColor", color);
        return SaveMat(m, path);
    }

    /// <summary>Makes the Lilita One TMP font (Resources/LHFont) plus an outlined material (Resources/LHFontOutline).</summary>
    public static TMP_FontAsset MakeFont()
    {
        const string path = "Assets/Polish/Resources/LHFont.asset";
        var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (existing != null) return existing;
        var ttf = AssetDatabase.LoadAssetAtPath<Font>("Assets/Polish/Fonts/LilitaOne-Regular.ttf");
        if (ttf == null) { Debug.LogError("[Polish] Missing Assets/Polish/Fonts/LilitaOne-Regular.ttf"); return null; }
        var fa = TMP_FontAsset.CreateFontAsset(ttf, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
        fa.name = "LHFont";
        string chars = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~·•×–—…";
        fa.TryAddCharacters(chars, out string missing);
        fa.atlasPopulationMode = AtlasPopulationMode.Static;
        AssetDatabase.CreateAsset(fa, path);
        fa.atlasTexture.name = "LHFont Atlas";
        fa.material.name = "LHFont Material";
        AssetDatabase.AddObjectToAsset(fa.atlasTexture, fa);
        AssetDatabase.AddObjectToAsset(fa.material, fa);
        EditorUtility.SetDirty(fa);

        var outline = new Material(fa.material) { name = "LHFontOutline" };
        outline.EnableKeyword("OUTLINE_ON");
        outline.SetFloat("_OutlineWidth", 0.28f);
        outline.SetColor("_OutlineColor", new Color(0.04f, 0.05f, 0.08f, 1f));
        outline.SetFloat("_FaceDilate", 0.18f);
        outline.EnableKeyword("UNDERLAY_ON");
        outline.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.55f));
        outline.SetFloat("_UnderlayOffsetX", 0.6f);
        outline.SetFloat("_UnderlayOffsetY", -0.6f);
        outline.SetFloat("_UnderlayDilate", 0.3f);
        outline.SetFloat("_UnderlaySoftness", 0.25f);
        AssetDatabase.CreateAsset(outline, "Assets/Polish/Resources/LHFontOutline.mat");

        var thin = new Material(fa.material) { name = "LHFontThin" };
        thin.EnableKeyword("OUTLINE_ON");
        thin.SetFloat("_OutlineWidth", 0.16f);
        thin.SetColor("_OutlineColor", new Color(0.04f, 0.05f, 0.08f, 1f));
        thin.SetFloat("_FaceDilate", 0.08f);
        AssetDatabase.CreateAsset(thin, "Assets/Polish/Resources/LHFontThin.mat");
        AssetDatabase.SaveAssets();
        return fa;
    }

    public static void RemoveCollider(GameObject go)
    {
        foreach (var c in go.GetComponents<Collider>()) Object.DestroyImmediate(c);
    }

    public static GameObject Child(Transform parent, string name)
    {
        Transform t = parent.Find(name);
        if (t != null) return t.gameObject;
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go;
    }

    public static GameObject Quad(Transform parent, string name, Material mat, Vector3 localPos, Vector3 localScale, Quaternion localRot)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = name;
        RemoveCollider(q);
        q.transform.SetParent(parent, false);
        q.transform.localPosition = localPos;
        q.transform.localRotation = localRot;
        q.transform.localScale = localScale;
        var r = q.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return q;
    }
}
