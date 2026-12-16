using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// FINAL UI (Lone Hero): starts the final UI layer.
///
/// Nothing is added to the scene. When the scene loads and the new UI ("LH HUD (new UI)") is there and
/// switched on, LHFinalUI is added next to it: a real main menu, MISSION START 3-2-1, HUD extras,
/// a full pause menu with SETTINGS, an animated results card and layered music.
/// With the old UI, or with Tools > Polish > Final UI > Turn OFF, nothing changes.
/// </summary>
public static class LHFinal
{
    private static LHFinalKit kit;
    private static bool loaded;

    public static LHFinalKit Kit
    {
        get
        {
            if (!loaded || kit == null)
            {
                kit = Resources.Load<LHFinalKit>("LHFinalKit");
                loaded = true;
            }
            return kit;
        }
    }

    public static bool On => Kit != null && Kit.on && Kit.font != null && Kit.round != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        loaded = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // "Enter Play Mode Options" (no scene reload) skips sceneLoaded for the first scene in the editor.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void FirstScene()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var s = SceneManager.GetSceneAt(i);
            if (s.isLoaded) OnSceneLoaded(s, LoadSceneMode.Single);
        }
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!On) return;
        LHHud hud = null;
        foreach (var g in scene.GetRootGameObjects())
        {
            if (g.name == "LH Final UI") return;   // already set up
            if (hud == null && g.activeInHierarchy) hud = g.GetComponentInChildren<LHHud>(false);
        }
        if (hud == null || hud.Game == null) return;
        var go = new GameObject("LH Final UI");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<LHFinalUI>().Init(hud);
    }
}

/// <summary>FINAL UI (Lone Hero): player options, saved in PlayerPrefs.</summary>
public static class LHSettings
{
    public static event Action Changed;

    public static float Music { get => PlayerPrefs.GetFloat("LH_Music", 0.7f); set { PlayerPrefs.SetFloat("LH_Music", Mathf.Clamp01(value)); Changed?.Invoke(); } }
    public static float Sfx { get => PlayerPrefs.GetFloat("LH_Sfx", 1f); set { PlayerPrefs.SetFloat("LH_Sfx", Mathf.Clamp01(value)); Changed?.Invoke(); } }
    /// <summary>0..1 slider; 0.5 = the game's normal mouse speed (x1.0), 0 = x0.3, 1 = x2.0.</summary>
    public static float Sensitivity { get => PlayerPrefs.GetFloat("LH_Sens", 0.5f); set { PlayerPrefs.SetFloat("LH_Sens", Mathf.Clamp01(value)); Changed?.Invoke(); } }
    public static bool InvertY { get => PlayerPrefs.GetInt("LH_InvertY", 0) == 1; set { PlayerPrefs.SetInt("LH_InvertY", value ? 1 : 0); Changed?.Invoke(); } }
    public static bool Shake { get => PlayerPrefs.GetInt("LH_Shake", 1) == 1; set { PlayerPrefs.SetInt("LH_Shake", value ? 1 : 0); Changed?.Invoke(); } }
    public static bool Markers { get => PlayerPrefs.GetInt("LH_Markers", 1) == 1; set { PlayerPrefs.SetInt("LH_Markers", value ? 1 : 0); Changed?.Invoke(); } }

    public static float SensitivityMultiplier
    {
        get
        {
            float v = Sensitivity;
            return v <= 0.5f ? Mathf.Lerp(0.3f, 1f, v / 0.5f) : Mathf.Lerp(1f, 2f, (v - 0.5f) / 0.5f);
        }
    }

    public static void Save() => PlayerPrefs.Save();

    public static void ResetAll()
    {
        foreach (var k in new[] { "LH_Music", "LH_Sfx", "LH_Sens", "LH_InvertY", "LH_Shake", "LH_Markers" }) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }
}

/// <summary>FINAL UI (Lone Hero): personal records, saved in PlayerPrefs.</summary>
public static class LHRecords
{
    public static float BestTime { get => PlayerPrefs.GetFloat("LH_BestTime", -1f); set => PlayerPrefs.SetFloat("LH_BestTime", value); }
    public static int BestStars { get => PlayerPrefs.GetInt("LH_BestStars", 0); set => PlayerPrefs.SetInt("LH_BestStars", value); }
    public static int MostDrones { get => PlayerPrefs.GetInt("LH_MostDrones", 0); set => PlayerPrefs.SetInt("LH_MostDrones", value); }
    public static int Runs { get => PlayerPrefs.GetInt("LH_Runs", 0); set => PlayerPrefs.SetInt("LH_Runs", value); }
    public static bool HasEscape => BestTime > 0f;
}
