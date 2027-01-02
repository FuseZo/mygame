using System;
using UnityEngine;

/// <summary>Builds the isometric tile and decal visuals from generated cells.</summary>
public sealed class MapRenderer : MonoBehaviour
{
    private Milestone1Config config;
    private TerrainCell[] cells;

    public void Initialize(Milestone1Config config, TerrainCell[] cells)
    {
        this.config = config ?? throw new ArgumentNullException(nameof(config));
        this.cells = cells ?? throw new ArgumentNullException(nameof(cells));
        if (config.terrainPalette == null)
        {
            throw new InvalidOperationException("The config has no terrain palette.");
        }

        int renderedTiles = 0;
        for (int y = 0; y < config.mapSize; y++)
        {
            for (int x = 0; x < config.mapSize; x++)
            {
                TerrainCell cell = cells[y * config.mapSize + x];
                string resource = cell.TransitionMask != 0 && cell.TransitionKind != cell.Kind
                    ? config.terrainPalette.GetTransitionResource(cell.Kind, cell.TransitionKind, cell.Variant)
                    : config.terrainPalette.GetBaseResource(cell.Kind, cell.Variant);
                Sprite sprite = ArtLibrary.Get(resource);
                var tile = new GameObject($"Tile_{x}_{y}");
                tile.transform.SetParent(transform, false);
                var renderer = tile.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.sortingLayerName = "Terrain";
                renderer.sortingOrder = IsoMath.DepthOrder(cell.Coordinate);

                Vector2 world = IsoMath.GridToWorld(cell.Coordinate, config.tileWidth, config.tileHeight);
                // The supplied tile includes a 13px side face below its 32px
                // top diamond. Center the top diamond on the logical grid point.
                float centerOffset = (sprite.bounds.size.y - config.tileHeight) * 0.5f;
                tile.transform.position = new Vector3(world.x, world.y - centerOffset, 0f);
                renderedTiles++;
            }
        }

        int renderedDecals = RenderDecals();
        GameLogger.Info($"Map rendered: {renderedTiles} tiles, {renderedDecals} decals");
    }

    private int RenderDecals()
    {
        if (config.terrainPalette.decals == null || config.terrainPalette.decals.Length == 0)
        {
            return 0;
        }

        var random = new System.Random(unchecked(config.seed ^ 0x68bc21eb));
        int count = 0;
        for (int y = 0; y < config.mapSize; y++)
        {
            for (int x = 0; x < config.mapSize; x++)
            {
                if (random.NextDouble() > config.decalChance)
                {
                    continue;
                }

                TerrainCell cell = cells[y * config.mapSize + x];
                string resource = config.terrainPalette.GetDecalResource(random.Next(0, 1000000));
                Sprite sprite = ArtLibrary.Get(resource);
                var decal = new GameObject($"Decal_{x}_{y}_{count}");
                decal.transform.SetParent(transform, false);
                var renderer = decal.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.sortingLayerName = "TerrainDecals";
                renderer.sortingOrder = IsoMath.DepthOrder(cell.Coordinate);
                Vector2 world = IsoMath.GridToWorld(cell.Coordinate, config.tileWidth, config.tileHeight);
                float offsetX = (float)(random.NextDouble() - 0.5) * config.tileWidth * 0.42f;
                float offsetY = (float)(random.NextDouble() - 0.5) * config.tileHeight * 0.30f;
                decal.transform.position = new Vector3(world.x + offsetX, world.y + offsetY, -1f);
                count++;
            }
        }

        return count;
    }
}
