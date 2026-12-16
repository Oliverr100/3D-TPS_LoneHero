using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// POLISH: High / Low graphics. High uses the "High Fidelity" quality level (anti-aliasing, 4 shadow
/// cascades, ambient occlusion); Low uses "Balanced" and shorter grass. The web build used to start
/// on Balanced, so this makes the browser version look like the editor. The choice is remembered.
/// </summary>
public static class LHGraphicsQuality
{
    const string Key = "lh_graphics_high";
    public static bool IsHigh { get; private set; } = true;

    public static void ApplySaved()
    {
        Apply(PlayerPrefs.GetInt(Key, 1) == 1);
    }

    public static void Toggle()
    {
        Apply(!IsHigh);
    }

    public static void Apply(bool high)
    {
        IsHigh = high;
        PlayerPrefs.SetInt(Key, high ? 1 : 0);
        int level = Find(high ? "High Fidelity" : "Balanced");
        if (level >= 0 && QualitySettings.GetQualityLevel() != level) QualitySettings.SetQualityLevel(level, true);

        // no MSAA (Low) -> use the cheaper SMAA edge smoothing on the camera instead
        Camera cam = Camera.main;
        if (cam != null)
        {
            var data = cam.GetComponent<UniversalAdditionalCameraData>();
            var urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            int msaa = urp != null ? urp.msaaSampleCount : 1;
            if (data != null)
            {
                data.antialiasing = msaa > 1 ? AntialiasingMode.None : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality = AntialiasingQuality.High;
            }
        }
    }

    private static int Find(string name)
    {
        string[] names = QualitySettings.names;
        for (int i = 0; i < names.Length; i++) if (names[i] == name) return i;
        return -1;
    }
}
