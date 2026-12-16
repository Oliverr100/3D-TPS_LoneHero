using TMPro;
using UnityEngine;

/// <summary>
/// FINAL UI (Lone Hero): what the final UI layer needs at runtime - the on/off switch, the font and the
/// UI sprites of the new UI. Lives in Assets/Polish/Resources/LHFinalKit.asset and is filled by
/// Tools > Polish > Final UI > Setup. Turning "on" off brings back the previous UI exactly.
/// </summary>
public class LHFinalKit : ScriptableObject
{
    [Tooltip("Turns the final UI layer (main menu, mission start, pause + settings, results, music) on or off.")]
    public bool on = true;

    [Header("Font (Lilita One)")]
    public TMP_FontAsset font;
    public Material outline;
    public Material thin;

    [Header("Sprites (Assets/Polish/UI)")]
    public Sprite round;
    public Sprite roundOutline;
    public Sprite white;
    public Sprite star;
    public Sprite clock;
    public Sprite drone;
    public Sprite heart;
    public Sprite cellOn;
    public Sprite cellOff;
    public Sprite diamond;
    public Sprite arrow;

    [Header("Music (Assets/Polish/Resources/LHMusic)")]
    public AudioClip musicExplore;
    public AudioClip musicAction;
}
