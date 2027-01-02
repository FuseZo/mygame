# The Sundered Crusade — Milestone 1, steps 1–3

A small Unity 6.3 LTS / C# playable prototype for:

1. a seeded 20×20 isometric map with Perlin-noise regions, transitions, and decals;
2. data-driven trees, rocks, and ore placed with deterministic Poisson-disk sampling and isometric depth sorting;
3. four-direction player movement with continuous collision and supplied Elias sprites.

The engine line in `sundered-crusade-world-and-agent-prompt.md` remains **Unity 6.3 LTS, C#**, matching this project. Tiles are 64×32 logical top faces; Elias frames are 48×64.

## Run

1. Install/open **Unity 6.3 LTS** in Unity Hub.
2. Open this repository folder as a Unity project.
3. Open `Assets/Scenes/Milestone1.unity`.
4. Press **Play**. The scene creates the map, nodes, camera, and player at runtime; no external packages or asset downloads are needed.

If your Hub offers a newer 6.3 patch, use that LTS patch. `ProjectSettings/ProjectVersion.txt` records the project baseline as `6000.3.0f1` (Unity's technical version for the 6.3 stream); Unity will write the exact installed patch and revision when you open it.

## Controls

| Input | Action |
| --- | --- |
| `W` / Up | Move up on screen |
| `D` / Right | Move right on screen |
| `S` / Down | Move down on screen |
| `A` / Left | Move left on screen |
| `R` | Regenerate the world with the configured seed |
| `F1` | Toggle verbose input/system logging |
| `F2` | Run world diagnostics and write the result to the Console |

Movement is screen-relative. On the isometric grid, these inputs follow diagonal grid axes so Elias moves straight up, right, down, or left on screen.

The on-screen panel repeats the controls and shows the seed, map size, node count, and player grid position.

## Test it

### Step 1 — map

- Confirm a 20×20 diamond-shaped Ashlands map is visible with ash, grass, and rocky regions.
- Look for transition tiles at region boundaries and small supplied ground decals.
- Note the seed, press `R`, and confirm the same layout returns. Change **Seed** on `Assets/Resources/Config/Milestone1Config.asset` in the Inspector, then press `R` to test another layout.

### Step 2 — nodes and depth

- Confirm trees, rocks, and orange/blue ore appear with spacing between nodes and a clear area around Elias.
- Walk Elias behind and in front of a tree or rock. Node and player sprites should exchange depth order according to their isometric grid position.
- The default data assets request 24 trees, 16 rocks, and 8 ore nodes (48 total). The Console should not contain placement warnings for the default seed.

### Step 3 — movement and collision

- Try each WASD/arrow direction and confirm both movement and the corresponding supplied Elias direction/animation.
- Walk into a tree, rock, ore node, and the map boundary; Elias should stop rather than pass through it.
- Press `F1` if verbose logging is off, then `F2`. The Console should report `SELF-TEST PASS`, including the cell count, spawn check, node bounds, and node spacing checks.

## Validation performed here

The following dependency-free checks can be rerun with Python 3:

```bash
python3 tools/validate_project.py
python3 -m py_compile tools/extract_sprites.py tools/create_unity_metadata.py
```

They check sprite dimensions/counts, resource paths, Unity GUID references, script metadata, and basic C# structure. The supplied PNGs can be regenerated with ImageMagick using:

```bash
python3 tools/extract_sprites.py
python3 tools/create_unity_metadata.py
```

**Unity play-testing was not run in this sandbox because no Unity Editor or C# compiler is installed.** The structural/asset validation passed; use the play-test steps above for the runtime check.

## Not done in this step

- Darkness, lantern fuel/radius, and altar refilling (step 4).
- Outlines, gathering, stump/rubble depletion, respawning, and pickaxe tiers (step 5).
- Inventory counters (step 6).
- Combat, NPCs, and houses are intentionally excluded from Milestone 1.

## Art and data notes

- The original supplied sheets are unchanged. `tools/extract_sprites.py` keys out only their known opaque preview backgrounds and uses point resizing; no external artwork is used.
- Generated resources live under `Assets/Resources/Art` and use point filtering with mipmaps disabled.
- Map generation, rendering, node placement, collision, and player movement are separate classes.
- Seed, map, placement, movement, camera, decal, and logging tuning live in `Milestone1Config.asset`; node counts, spacing, collision radii, and sprite variants live in the node Definition assets.
