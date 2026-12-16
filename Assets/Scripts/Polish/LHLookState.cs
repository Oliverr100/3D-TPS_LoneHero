using System;
using UnityEngine;

/// <summary>
/// POLISH: remembers the old and the new look of the level (positions, lighting, trees, models)
/// so Tools > Polish > Use Old Look / Use New Look can switch between them at any time.
/// Only data - nothing happens at runtime.
/// </summary>
public class LHLookState : MonoBehaviour
{
    [Serializable]
    public struct TreeRec
    {
        public Vector3 position;
        public float widthScale, heightScale, rotation;
        public Color32 color, lightmapColor;
        public int prototypeIndex;
    }

    public bool Built;
    public bool NewLookActive;

    [Header("objects")]
    public GameObject MapRoot;
    public GameObject[] NewOnlyObjects;
    public GameObject[] OldOnlyObjects;
    public Renderer[] OldOnlyRenderers;

    [Header("moved objects")]
    public Transform[] Moved;
    public Vector3[] OldPos, NewPos;
    public Quaternion[] OldRot, NewRot;

    [Header("references that change")]
    public EnemyBehavior MainEnemy;
    public Transform OldRoute, NewRoute;
    public Transform OldMuzzle, NewMuzzle;
    public LHExitGate Gate;

    [Header("lighting")]
    public Quaternion OldSunRot, NewSunRot;
    public float OldSunIntensity, NewSunIntensity;
    public bool OldFog;
    public FogMode OldFogMode;
    public Color OldFogColor;
    public float OldFogDensity, OldFogStart, OldFogEnd;

    [Header("terrain")]
    public float OldBillboardDistance;
    public int OldFullLodCount;
    public TreeRec[] OldTrees, NewTrees;

    [Header("terrain detail pass (textures, tree kinds)")]
    public bool DetailBuilt;
    public TerrainLayer[] OldTerrainLayers, NewTerrainLayers;
    public string OldAlphaPath, NewAlphaPath;
    public GameObject[] OldTreePrefabs, NewTreePrefabs;
    public float OldPixelError;
    public bool OldDrawInstanced;
}
