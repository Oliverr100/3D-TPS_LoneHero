using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// POLISH helper (editor only, read-only): writes the open scene's objects and settings into
/// Temp/LHReport.txt so the polish can be planned. It changes nothing.
/// </summary>
public static class LHInspector
{
    [MenuItem("Tools/Polish/Write Scene Report")]
    public static void Write()
    {
        var sb = new StringBuilder();
        Scene s = SceneManager.GetActiveScene();
        sb.AppendLine("##### SCENE " + s.path);
        sb.AppendLine("RenderSettings: skybox=" + Name(RenderSettings.skybox) + " fog=" + RenderSettings.fog + " fogColor=" + RenderSettings.fogColor
                      + " fogDensity=" + RenderSettings.fogDensity + " ambientMode=" + RenderSettings.ambientMode + " ambientLight=" + RenderSettings.ambientLight
                      + " sun=" + Name(RenderSettings.sun));
        sb.AppendLine("Pipeline: " + Name(GraphicsSettings.renderPipelineAsset) + "  quality pipeline=" + Name(QualitySettings.renderPipeline) + " quality=" + QualitySettings.names[QualitySettings.GetQualityLevel()]);

        // where the many prefab instances come from
        var counts = new Dictionary<string, int>();
        foreach (var root in s.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) continue;
                string p = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject);
                counts[p] = counts.TryGetValue(p, out int n) ? n + 1 : 1;
            }
        foreach (var kv in counts.OrderByDescending(k => k.Value)) sb.AppendLine("PREFAB x" + kv.Value + "  " + kv.Key);

        foreach (GameObject root in s.GetRootGameObjects()) Dump(root.transform, "", sb, 0);

        // the bullet prefab
        var bullet = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Bullet.prefab");
        if (bullet != null) { sb.AppendLine("##### PREFAB Assets/Bullet.prefab"); Dump(bullet.transform, "", sb, 0); }

        // asset folders that could help the polish
        foreach (string folder in new[] { "Assets/3D", "Assets/Darth_Artisan", "Assets/Cartoon_Texture_Pack", "Assets/Material", "Assets/Animation", "Assets/TerrainSampleAssets" })
        {
            sb.AppendLine("##### FOLDER " + folder);
            var byType = new Dictionary<string, List<string>>();
            foreach (string guid in AssetDatabase.FindAssets("", new[] { folder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetDatabase.IsValidFolder(p)) continue;
                var type = AssetDatabase.GetMainAssetTypeAtPath(p);
                string k = type == null ? "?" : type.Name;
                if (!byType.ContainsKey(k)) byType[k] = new List<string>();
                byType[k].Add(p.Substring(folder.Length + 1));
            }
            foreach (var kv in byType) sb.AppendLine("  " + kv.Key + " x" + kv.Value.Count + ": " + string.Join(", ", kv.Value.Take(40)));
        }

        Directory.CreateDirectory("Temp");
        File.WriteAllText("Temp/LHReport.txt", sb.ToString());
        Debug.Log("[Polish] Scene report written to Temp/LHReport.txt (" + sb.Length + " characters).");
    }

    private static string Name(Object o) => o == null ? "null" : o.name;

    private static void Dump(Transform t, string ind, StringBuilder sb, int depth)
    {
        bool prefabChild = depth > 0 && PrefabUtility.IsPartOfPrefabInstance(t.gameObject) && !PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject);
        if (prefabChild) return;   // don't list the insides of trees and rocks
        bool isPrefabRoot = PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject);
        sb.AppendLine(ind + "* " + t.name + (t.gameObject.activeSelf ? "" : " (inactive)") + " layer=" + LayerMask.LayerToName(t.gameObject.layer)
                      + " tag=" + t.tag + " pos=" + t.position.ToString("0.0") + " rot=" + t.eulerAngles.ToString("0") + " scale=" + t.lossyScale.ToString("0.00")
                      + (isPrefabRoot ? " PREFAB=" + Path.GetFileName(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject)) : ""));
        if (isPrefabRoot && depth > 0) return;
        foreach (Component c in t.GetComponents<Component>())
        {
            if (c == null) { sb.AppendLine(ind + "   - (missing script)"); continue; }
            if (c is Transform) continue;
            sb.Append(ind + "   - " + c.GetType().Name + ":");
            var so = new SerializedObject(c);
            var it = so.GetIterator();
            bool enter = true;
            int n = 0;
            while (it.NextVisible(enter) && n < 40)
            {
                enter = false;
                if (it.name == "m_Script") continue;
                string v = Value(it);
                if (v == null) continue;
                sb.Append(" " + it.name + "=" + v + ";");
                n++;
            }
            sb.AppendLine();
        }
        int shown = 0;
        foreach (Transform ch in t)
        {
            if (depth >= 6) break;
            if (++shown > 60) { sb.AppendLine(ind + "  ... " + (t.childCount - 60) + " more"); break; }
            Dump(ch, ind + "  ", sb, depth + 1);
        }
    }

    private static string Value(SerializedProperty p)
    {
        switch (p.propertyType)
        {
            case SerializedPropertyType.Integer: return p.intValue.ToString();
            case SerializedPropertyType.Boolean: return p.boolValue ? "1" : "0";
            case SerializedPropertyType.Float: return p.floatValue.ToString("0.###");
            case SerializedPropertyType.String: return "\"" + (p.stringValue.Length > 60 ? p.stringValue.Substring(0, 60) + "..." : p.stringValue).Replace("\n", "\\n") + "\"";
            case SerializedPropertyType.Color: return p.colorValue.ToString();
            case SerializedPropertyType.ObjectReference:
                if (p.objectReferenceValue == null) return "null";
                string ap = AssetDatabase.GetAssetPath(p.objectReferenceValue);
                return p.objectReferenceValue.name + (string.IsNullOrEmpty(ap) ? "" : "(" + ap + ")");
            case SerializedPropertyType.Enum: return p.enumValueIndex >= 0 && p.enumValueIndex < p.enumDisplayNames.Length ? p.enumDisplayNames[p.enumValueIndex] : p.intValue.ToString();
            case SerializedPropertyType.Vector2: return p.vector2Value.ToString();
            case SerializedPropertyType.Vector3: return p.vector3Value.ToString();
            case SerializedPropertyType.LayerMask: return p.intValue.ToString();
            case SerializedPropertyType.Generic:
                if (p.isArray)
                {
                    if (p.arraySize > 0 && p.arraySize <= 4)
                    {
                        var parts = new List<string>();
                        for (int i = 0; i < p.arraySize; i++)
                        {
                            var e = p.GetArrayElementAtIndex(i);
                            parts.Add(e.propertyType == SerializedPropertyType.ObjectReference ? Value(e) : "..");
                        }
                        return "[" + string.Join(",", parts) + "]";
                    }
                    return "[" + p.arraySize + "]";
                }
                return null;
            default: return null;
        }
    }
}
