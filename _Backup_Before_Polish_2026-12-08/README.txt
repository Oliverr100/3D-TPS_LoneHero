Lone Hero - backup made on 8 Dec 2026, just before the polish pass
==================================================================

This is the game exactly as it was before the polish (after your 8 Dec git pull):
the game scene, the bullet prefab, the terrain (New Terrain.asset) and every script, in the same folder layout as the project.
Your GitHub repo also still has this version (the last commit is "Recheck", 14 Oct).

Quick switch (no files needed): in Unity use Tools > Polish > Use Old Look and Use Old UI.
(The new camera, effects and sounds stay; this full restore removes those too.)

To go back to this version completely:
1. Close Unity.
2. Copy the "Assets" folder from this backup over the project's "Assets" folder (replace files).
3. Delete the folders the polish ADDED (they are not in this backup):
     Assets/Polish/
     Assets/Scripts/Polish/
4. Open Unity again.
