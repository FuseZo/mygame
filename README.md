# The Sundered Crusade — Perlin + WFC world update

A small Unity 6.3 LTS / C# playable prototype with:

1. a deterministic **64×64** isometric map whose Perlin-noise weights are resolved by Wave Function Collapse (WFC), including terrain transitions and decals;
2. a seeded WFC layout with Poisson-disk-style exclusion zones, **120 trees + 80 rocks + 40 ore = 240 regular nodes**, and one visual altar/landmark;
3. the existing eight-direction simultaneous player movement, continuous collision, isometric depth sorting, and Elias sprites; and
4. an orthographic camera that follows Elias during play.

The engine line in `sundered-crusade-world-and-agent-prompt.md` remains **Unity 6.3 LTS, C#**, matching this project. Tiles are 64×32 logical top faces; Elias frames are 48×64. The altar draft sprite is 64×80.

## Run

1. Install/open **Unity 6.3 LTS** in Unity Hub, using the installed **6000.3.31f1** Editor for this checkout.
2. Open this repository folder as a Unity project.
3. Open `Assets/Scenes/Milestone1.unity`.
4. Press **Play**. The scene creates the map, WFC layout, altar, camera, and player at runtime; no external packages or asset downloads are needed for the generation code.

The project is configured for Unity `6000.3.31f1`. If your Hub has a different installed patch, select that Editor in Hub and update `ProjectSettings/ProjectVersion.txt` and the baseline in `tools/create_unity_metadata.py` together.

For the report and the existing user-supplied Play mode captures, see [inGane.md](inGane.md). Those captures are historical 20×20/48-node Milestone 1 images, not captures of this WFC update.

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

Movement remains screen-relative and supports all eight directions when keys are held together. Opposite keys cancel, including their arrow-key aliases. The input layer converts the screen direction to the corresponding isometric grid direction, then normalizes the world vector so diagonal movement has the same speed as cardinal movement.

The eight Elias sets are **North, NorthEast, East, SouthEast, South, SouthWest, West, NorthWest**. The diagonal mapping is `W+A` → NorthWest (supplied column 0), `W+D` → NorthEast (column 1), `S+A` → SouthWest (column 2), and `S+D` → SouthEast (column 3). North, East, South, and West currently use clearly tagged draft placeholder frames; their magenta corner tag and the palette's `placeholder: 1` flag identify them as temporary art.

The on-screen panel repeats the controls and shows the seed, map size, regular-node count, altar count, player grid position, and current facing direction.

## Test it in Unity

### Map and deterministic generation

- Confirm a **64×64** diamond-shaped Ashlands map is visible with ash, grass, and rocky regions, transition tiles, and ground decals.
- The Console should report `Map generated: 64x64` with the configured seed and `Perlin + WFC`.
- Note the seed, press `R`, and confirm the same terrain and layout return. Change **Seed** on `Assets/Resources/Config/Milestone1Config.asset` in the Inspector, then press `R` to test another deterministic layout.
- Perlin supplies the terrain and layout weights; WFC performs the observations and adjacency propagation. `wfcAttempts` controls deterministic retries, with relaxed adjacency only as a fallback for difficult terrain attempts.

### Nodes, altar, and depth

- Confirm **120 trees, 80 rocks, and 40 ore** appear, for **240 regular nodes**, plus **one altar**. The default node assets are in `Assets/Resources/Config/Nodes/`.
- The Console should report `WFC layout complete: 240 nodes + 1 altar` and should not contain placement warnings for the default seed.
- Walk Elias behind and in front of a tree, rock, ore node, and the altar. Node, altar, and player sprites should exchange depth order according to their isometric grid position.
- Walk into the altar: it should block movement through `WorldCollision`, just like the other world objects. It is only a visual/collision landmark; **there is no fuel drain, lantern refill, gathering, or respawn mechanic attached to it**.
- The spawn area remains clear, and node/altar exclusion zones preserve the configured spacing.

### Movement, camera, and diagnostics

- Try each WASD/arrow direction and all four paired-key diagonals; confirm both movement and the corresponding Elias direction/animation.
- Hold `A+D` and `W+S` and confirm that Elias stops; opposite keys must not be interpreted as diagonal movement.
- Move Elias around the map and confirm that the orthographic camera follows the player rather than remaining fixed at the map center.
- Walk into a regular node, the altar, and the map boundary; Elias should stop rather than pass through it.
- Press `F1` if verbose logging is off, then `F2`. A successful new build should report `SELF-TEST PASS`, including the 4096-cell count, eight-direction mapping, opposite-key cancellation, spawn check, exact node/altar counts, object bounds/spacing, collision registration, and camera tracking.

## Validation performed here

The following dependency-free checks can be rerun with Python 3:

```bash
python3 tools/validate_project.py
python3 -m py_compile tools/extract_sprites.py tools/create_unity_metadata.py tools/generate_elias_placeholders.py tools/generate_altar_placeholder.py tools/validate_project.py
```

They check sprite dimensions/counts, resource paths, Unity GUID references, script metadata, the 64×64 configuration, exact node/altar counts, and basic C# structure/integration hooks. The supplied PNGs and draft placeholders can be regenerated using:

```bash
python3 tools/extract_sprites.py
python3 tools/generate_altar_placeholder.py
python3 tools/create_unity_metadata.py
```

**Unity play-testing was not performed by the agent in this sandbox.** The structural/asset validation and C# parser checks passed; the local Unity package-resolution error (`com.unity.modules.sprite@1.0.0 cannot be found`) remains unresolved. See [inGane.md](inGane.md) for the older user-supplied play-test captures and their historical results.

## Not done in this update

- Darkness, lantern fuel/radius, and altar refilling remain excluded; the altar is visual/collision/depth only.
- Outlines, gathering, stump/rubble depletion, respawning, and pickaxe tiers remain excluded.
- Inventory counters, combat, NPCs, and houses remain excluded.

## Art and data notes

- The original supplied sheets are unchanged. `tools/extract_sprites.py` keys out only their known opaque preview backgrounds and uses point resizing; no external artwork is used.
- The same extraction command also runs `tools/generate_elias_placeholders.py` to create 24 original, clearly tagged draft cardinal frames. The supplied 24 Elias frames remain intact for the diagonal sets, giving 48 frames across eight logical directions.
- `tools/generate_altar_placeholder.py` creates the original 64×80 draft altar sprite with a magenta temporary-art tag.
- Generated resources live under `Assets/Resources/Art` and use point filtering with mipmaps disabled.
- Map generation, WFC solving, WFC layout placement, rendering, collision, and player movement are separate classes.
- Seed, map, WFC retry, placement spacing, movement, camera, decal, and logging tuning live in `Milestone1Config.asset`; node/altar counts, spacing, collision radii, and sprite variants live in the definition assets.
