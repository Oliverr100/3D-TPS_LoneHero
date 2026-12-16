using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// FINAL UI (Lone Hero), editor only.
///
/// Tools > Polish > Final UI > Setup        fills Assets/Polish/Resources/LHFinalKit.asset (font, sprites, music)
/// Tools > Polish > Final UI > Turn ON/OFF  switches the final UI layer (and the custom web page) on or off
/// Tools > Polish > Final UI > Test > ...   reset options, pretend a slow best time (to see NEW BEST TIME), restore it
/// Tools > Polish > Final UI > WebGL Test Build (no browser)  builds to Builds/WebGL-Test, summary in Temp/LHBuild.txt
///
/// In play mode (editor only): F6 = alarm banner, F7 = kill feed + repair, F8 = lose 3 health, F9 = win now, F10 = lose now.
/// </summary>
public static class LHFinalSetup
{
    private const string KitPath = "Assets/Polish/Resources/LHFinalKit.asset";
    private const string Ui = "Assets/Polish/UI/";
    private const string MusicFolder = "Assets/Polish/Resources/LHMusic/";
    private const string TemplateFolder = "Assets/WebGLTemplates/LoneHero";
    private const string RealBestKey = "LH_RealBestTime_Backup";

    private static readonly List<string> missing = new List<string>();

    private static Sprite S(string file)
    {
        var s = AssetDatabase.LoadAllAssetsAtPath(Ui + file).OfType<Sprite>().FirstOrDefault();
        if (s == null) missing.Add(file);
        return s;
    }

    private static AudioClip Music(string file)
    {
        string path = MusicFolder + file;
        var ai = AssetImporter.GetAtPath(path) as AudioImporter;
        if (ai != null)
        {
            ai.forceToMono = false;
            ai.loadInBackground = false;
            var st = ai.defaultSampleSettings;
            st.loadType = AudioClipLoadType.CompressedInMemory;
            st.compressionFormat = AudioCompressionFormat.Vorbis;
            st.quality = 0.55f;
            ai.defaultSampleSettings = st;
            ai.SaveAndReimport();
        }
        var c = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (c == null) missing.Add(file);
        return c;
    }

    [MenuItem("Tools/Polish/Final UI/Setup (font, sprites, music)", false, 100)]
    public static void Setup()
    {
        missing.Clear();
        var kit = AssetDatabase.LoadAssetAtPath<LHFinalKit>(KitPath);
        bool isNew = kit == null;
        if (isNew) kit = ScriptableObject.CreateInstance<LHFinalKit>();

        kit.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Polish/Resources/LHFont.asset");
        kit.outline = AssetDatabase.LoadAssetAtPath<Material>("Assets/Polish/Resources/LHFontOutline.mat");
        kit.thin = AssetDatabase.LoadAssetAtPath<Material>("Assets/Polish/Resources/LHFontThin.mat");
        if (kit.font == null) missing.Add("LHFont.asset (build the new UI first)");
        kit.round = S("ui_round.png");
        kit.roundOutline = S("ui_round_outline.png");
        kit.white = S("ui_white.png");
        kit.star = S("ui_star.png");
        kit.clock = S("ui_clock.png");
        kit.drone = S("ui_drone.png");
        kit.heart = S("ui_heart.png");
        kit.cellOn = S("ui_cell_on.png");
        kit.cellOff = S("ui_cell_off.png");
        kit.diamond = S("ui_diamond.png");
        kit.arrow = S("ui_arrow.png");
        kit.musicExplore = Music("lh_explore.ogg");
        kit.musicAction = Music("lh_action.ogg");

        if (isNew) AssetDatabase.CreateAsset(kit, KitPath);
        else EditorUtility.SetDirty(kit);
        AssetDatabase.SaveAssets();
        SetTemplate(kit.on);

        string report = missing.Count == 0 ? "everything found" : "MISSING: " + string.Join(", ", missing);
        Directory.CreateDirectory("Temp");
        File.WriteAllText("Temp/LHSetup.txt", "kit: " + KitPath + "\non: " + kit.on + "\n" + report + "\ntemplate: " + PlayerSettings.WebGL.template);
        Debug.Log("[Final UI] Setup done (" + report + "). Final UI is " + (kit.on ? "ON" : "OFF") + ".");
    }

    private static void SetTemplate(bool on)
    {
        if (on && Directory.Exists(TemplateFolder)) PlayerSettings.WebGL.template = "PROJECT:LoneHero";
        else if (!on) PlayerSettings.WebGL.template = "APPLICATION:Default";
    }

    private static void Switch(bool on)
    {
        var kit = AssetDatabase.LoadAssetAtPath<LHFinalKit>(KitPath);
        if (kit == null) { Setup(); kit = AssetDatabase.LoadAssetAtPath<LHFinalKit>(KitPath); }
        if (kit == null) return;
        kit.on = on;
        EditorUtility.SetDirty(kit);
        AssetDatabase.SaveAssets();
        SetTemplate(on);
        Debug.Log("[Final UI] Final UI layer is now " + (on ? "ON" : "OFF (the game looks exactly like before)") + ".");
    }

    [MenuItem("Tools/Polish/Final UI/Turn ON", false, 120)]
    public static void TurnOn() => Switch(true);

    [MenuItem("Tools/Polish/Final UI/Turn OFF", false, 121)]
    public static void TurnOff() => Switch(false);

    [MenuItem("Tools/Polish/Final UI/Test/Reset options (music, sound, mouse...)", false, 140)]
    public static void ResetOptions()
    {
        LHSettings.ResetAll();
        Debug.Log("[Final UI] Options reset to default.");
    }

    [MenuItem("Tools/Polish/Final UI/Test/Pretend best time = 10 min (to see NEW BEST TIME)", false, 141)]
    public static void PretendBest()
    {
        if (!EditorPrefs.HasKey(RealBestKey)) EditorPrefs.SetFloat(RealBestKey, PlayerPrefs.GetFloat("LH_BestTime", -1f));
        PlayerPrefs.SetFloat("LH_BestTime", 600f);
        PlayerPrefs.Save();
        Debug.Log("[Final UI] Best time set to 10:00 for testing. Use Restore real best afterwards.");
    }

    [MenuItem("Tools/Polish/Final UI/Test/Restore real best", false, 142)]
    public static void RestoreBest()
    {
        if (!EditorPrefs.HasKey(RealBestKey)) { Debug.Log("[Final UI] Nothing to restore."); return; }
        float real = EditorPrefs.GetFloat(RealBestKey);
        PlayerPrefs.SetFloat("LH_BestTime", real);
        PlayerPrefs.Save();
        EditorPrefs.DeleteKey(RealBestKey);
        Debug.Log("[Final UI] Real best time restored: " + real);
    }

    [MenuItem("Tools/Polish/Final UI/Test/Clear all records (best time, stars, drones)", false, 143)]
    public static void ClearRecords()
    {
        foreach (var k in new[] { "LH_BestTime", "LH_BestStars", "LH_MostDrones", "LH_Runs" }) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.Save();
        Debug.Log("[Final UI] Records cleared.");
    }

    [MenuItem("Tools/Polish/Final UI/WebGL Test Build (no browser)", false, 160)]
    public static void WebGLTest()
    {
        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var options = new BuildPlayerOptions { scenes = scenes, locationPathName = "Builds/WebGL-Test", target = BuildTarget.WebGL, options = BuildOptions.None };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary s = report.summary;
        string text = "result: " + s.result
                      + "\ntemplate: " + PlayerSettings.WebGL.template
                      + "\nscenes: " + string.Join(", ", scenes)
                      + "\nsize: " + (s.totalSize / (1024f * 1024f)).ToString("0.0") + " MB"
                      + "\ntime: " + s.totalTime
                      + "\nerrors: " + s.totalErrors + "  warnings: " + s.totalWarnings
                      + "\noutput: " + s.outputPath;
        foreach (var step in report.steps)
            foreach (var msg in step.messages)
                if (msg.type == LogType.Error || msg.type == LogType.Exception)
                    text += "\nERROR in " + step.name + ": " + msg.content;
        Directory.CreateDirectory("Temp");
        File.WriteAllText("Temp/LHBuild.txt", text);
        Debug.Log("[Final UI] WebGL build: " + s.result);
    }
}
