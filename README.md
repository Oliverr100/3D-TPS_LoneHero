<p align="center">
  <a href="https://oliverrr100.itch.io/tps-lone-hero"><picture><source type="image/avif" srcset="https://github.com/Oliverr100/Oliverr100/raw/main/assets/card-lone-hero.avif"><img src="https://github.com/Oliverr100/Oliverr100/raw/main/assets/card-lone-hero.webp" alt="Lone Hero gameplay: a small robot hero sprints through a forest, grabs a power cell, sets off the alarm and destroys the drone that attacks." width="100%"></picture></a>
</p>

# Lone Hero

A third-person stealth and action shooter. Stranded in a forest arena and outnumbered by patrolling drones, you find the four power cells, open the exit gate and escape. Every cell you take sets off an alarm, so the drones get faster and sharper as you go. Made in Unity 2022.3 with C#.

**[Play it in your browser on itch.io](https://oliverrr100.itch.io/tps-lone-hero)**

## How to play

- **Move:** W A S D
- **Aim:** mouse (click the game to lock the mouse)
- **Shoot:** left click, hold to keep firing
- **Jump:** Space or J
- **Sprint:** Shift
- **Pause:** Esc (settings are in the pause menu)
- Collect all 4 power cells to open the gate, then escape through it. Repair kits give health back. Stars are for escaping, finishing under 3:30 and destroying 6 or more drones.

## How it works

- `PlayerBehavior.cs` moves the hero with physics, checks for ground before each jump and fires bullets toward the crosshair.
- `EnemyBehavior.cs` walks a patrol route on a NavMesh. Drones spot you by line of sight, chase you, wind up before they hit, hear gunshots, search and go back to patrolling.
- `ItemBehavior.cs` and `GameBehavior.cs` track power cells and health, and open the exit gate once every cell is found.
- `CameraBehavior.cs` is a smooth over-the-shoulder camera that stays out of walls and trees and shakes on hits.
- `Scripts/Polish` holds the polish: Challenge Mode (shrine guards, alarms, turret drones and an escape wave), effects and sounds, the detailed map (terrain with normal maps, about 55,000 grass clumps drawn with GPU instancing, a custom grass shader) and a Graphics High / Low option.
- `Scripts/Polish/Final` builds the final UI from code: the main menu with your best run, a MISSION START countdown, alarm banner, kill feed, pause and settings menus (sensitivity, invert Y, shake, markers, graphics), an animated results card and music that switches to an action layer during chases. **Tools > Polish** switches between the old and new versions.

## Built with

Unity 2022.3 LTS (2022.3.62f3), C#, the Universal Render Pipeline, the NavMesh system and TextMesh Pro. Models and sounds by Kenney (CC0), see `Assets/Polish/CREDITS.txt`.

## Open the project

Use **Code > Download ZIP** (about 80 MB), unzip it, add the folder in Unity Hub and open it with Unity 2022.3.62f3. Cloning works too, but it also downloads more than 2 GB of old history. The newest build is on [itch.io](https://oliverrr100.itch.io/tps-lone-hero).

---

More of my games are on my [GitHub profile](https://github.com/Oliverr100) and on [itch.io](https://oliverrr100.itch.io/).
