# The Sundered Crusade — Milestone 1, steps 1–3

A small Unity 6.3 LTS / C# playable prototype for:

1. a seeded 20×20 isometric map with Perlin-noise regions, transitions, and decals;
2. data-driven trees, rocks, and ore placed with deterministic Poisson-disk sampling and isometric depth sorting;
3. eight-direction simultaneous player movement with continuous collision and Elias sprites.

The engine line in `sundered-crusade-world-and-agent-prompt.md` remains **Unity 6.3 LTS, C#**, matching this project. Tiles are 64×32 logical top faces; Elias frames are 48×64.

## Run

1. Install/open **Unity 6.3 LTS** in Unity Hub.
2. Open this repository folder as a Unity project.
3. Open `Assets/Scenes/Milestone1.unity`.
4. Press **Play**. The scene creates the map, nodes, camera, and player at runtime; no external packages or asset downloads are needed.

The project is configured for Unity `6000.3.31f1` (Unity 6.3). If your Hub has a different installed 6.3 patch, select that Editor in Hub and update `ProjectSettings/ProjectVersion.txt` to match; the baseline in `tools/create_unity_metadata.py` should be updated as well so regeneration does not restore an older version.

For the Milestone 1 report and in-game screenshots, see [inGane.md](inGane.md).

## Controls

| Input | Action |
| --- | --- |
| `W` / Up | Move up on screen |
| `D` / Right | Move right on screen |
| `S` / Down | Move down on screen |
| `A` / Left | Move left on screen |
| `W` + `A` | Move up-left on screen |
| `W` + `D` | Move up-right on screen |
| `S` + `A` | Move down-left on screen |
| `S` + `D` | Move down-right on screen |
| `A` + `D` or `W` + `S` | Cancel; do not move |
| `R` | Regenerate the world with the configured seed |
| `F1` | Toggle verbose input/system logging |
| `F2` | Run world diagnostics and write the result to the Console |

Movement is screen-relative and supports all eight directions when keys are held together. The input layer converts the screen direction to the corresponding isometric grid direction, then normalizes the world vector so diagonal movement has the same speed as cardinal movement. Arrow keys work as aliases for WASD.

The eight Elias sets are **North, NorthEast, East, SouthEast, South, SouthWest, West, NorthWest**. The diagonal mapping is `W+A` → NorthWest (supplied column 0), `W+D` → NorthEast (column 1), `S+A` → SouthWest (column 2), and `S+D` → SouthEast (column 3). North, East, South, and West currently use clearly tagged draft placeholder frames; their magenta corner tag and the palette's `placeholder: 1` flag identify them as temporary art.

The on-screen panel repeats the controls and shows the seed, map size, node count, player grid position, and current facing direction.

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

- Try each WASD/arrow direction and all four paired-key diagonals; confirm both movement and the corresponding Elias direction/animation.
- Hold `A+D` and `W+S` and confirm that Elias stops; opposite keys must not be interpreted as diagonal movement.
- Walk into a tree, rock, ore node, and the map boundary; Elias should stop rather than pass through it.
- Press `F1` if verbose logging is off, then `F2`. The Console should report `SELF-TEST PASS`, including the cell count, eight-direction mapping, opposite-key cancellation, spawn check, node bounds, and node spacing checks.

## Validation performed here

The following dependency-free checks can be rerun with Python 3:

```bash
python3 tools/validate_project.py
python3 -m py_compile tools/extract_sprites.py tools/create_unity_metadata.py tools/generate_elias_placeholders.py tools/validate_project.py
```

They check sprite dimensions/counts, resource paths, Unity GUID references, script metadata, and basic C# structure. The supplied PNGs and draft placeholders can be regenerated using:

```bash
python3 tools/extract_sprites.py
python3 tools/create_unity_metadata.py
```

**Unity play-testing was performed by the user; the agent did not run Unity Editor in this sandbox.** The structural/asset validation passed; see [inGane.md](inGane.md) for the user-supplied play-test captures and results.

## Not done in this step

- Darkness, lantern fuel/radius, and altar refilling (step 4).
- Outlines, gathering, stump/rubble depletion, respawning, and pickaxe tiers (step 5).
- Inventory counters (step 6).
- Combat, NPCs, and houses are intentionally excluded from Milestone 1.

## Art and data notes

- The original supplied sheets are unchanged. `tools/extract_sprites.py` keys out only their known opaque preview backgrounds and uses point resizing; no external artwork is used.
- The same extraction command also runs `tools/generate_elias_placeholders.py` to create 24 original, clearly tagged draft cardinal frames. The supplied 24 Elias frames remain intact for the diagonal sets, giving 48 frames across eight logical directions.
- Generated resources live under `Assets/Resources/Art` and use point filtering with mipmaps disabled.
- Map generation, rendering, node placement, collision, and player movement are separate classes.
- Seed, map, placement, movement, camera, decal, and logging tuning live in `Milestone1Config.asset`; node counts, spacing, collision radii, and sprite variants live in the node Definition assets.
