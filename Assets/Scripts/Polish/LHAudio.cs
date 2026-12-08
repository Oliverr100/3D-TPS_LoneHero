using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// POLISH: tiny sound player. Clips live in Assets/Polish/Resources/LHAudio (Kenney CC0 sounds).
/// Play() is a 2D sound (UI, player), PlayAt() is a 3D sound that gets quieter with distance.
/// </summary>
public static class LHAudio
{
    public static float Volume = 1f;

    private static readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
    private static AudioSource[] _flat;
    private static AudioSource[] _spatial;
    private static int _nextFlat, _nextSpatial;
    private static GameObject _host;

    public static AudioClip Clip(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        if (_clips.TryGetValue(name, out AudioClip c) && c != null) return c;
        c = Resources.Load<AudioClip>("LHAudio/" + name);
        _clips[name] = c;
        return c;
    }

    private static void EnsureHost()
    {
        if (_host != null) return;
        _host = new GameObject("LH Audio");
        _flat = new AudioSource[10];
        for (int i = 0; i < _flat.Length; i++)
        {
            _flat[i] = _host.AddComponent<AudioSource>();
            _flat[i].playOnAwake = false;
            _flat[i].spatialBlend = 0f;
        }
        _spatial = new AudioSource[16];
        for (int i = 0; i < _spatial.Length; i++)
        {
            var go = new GameObject("3D sound " + i);
            go.transform.SetParent(_host.transform);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 4f;
            s.maxDistance = 45f;
            s.dopplerLevel = 0f;
            _spatial[i] = s;
        }
    }

    /// <summary>2D sound (always the same loudness).</summary>
    public static void Play(string name, float volume = 1f, float pitchVariation = 0.05f, float pitch = 1f)
    {
        AudioClip c = Clip(name);
        if (c == null) return;
        EnsureHost();
        AudioSource s = _flat[_nextFlat];
        _nextFlat = (_nextFlat + 1) % _flat.Length;
        s.pitch = pitch * (1f + Random.Range(-pitchVariation, pitchVariation));
        s.PlayOneShot(c, volume * Volume);
    }

    /// <summary>3D sound at a point in the world.</summary>
    public static void PlayAt(string name, Vector3 position, float volume = 1f, float pitchVariation = 0.06f, float maxDistance = 45f)
    {
        AudioClip c = Clip(name);
        if (c == null) return;
        EnsureHost();
        AudioSource s = _spatial[_nextSpatial];
        _nextSpatial = (_nextSpatial + 1) % _spatial.Length;
        s.transform.position = position;
        s.maxDistance = maxDistance;
        s.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        s.clip = c;
        s.volume = volume * Volume;
        s.Play();
    }

    public static void PlayRandom(string[] names, float volume = 1f, float pitchVariation = 0.08f)
    {
        if (names == null || names.Length == 0) return;
        Play(names[Random.Range(0, names.Length)], volume, pitchVariation);
    }
}
