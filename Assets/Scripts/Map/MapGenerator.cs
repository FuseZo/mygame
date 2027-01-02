using System;
using UnityEngine;

public struct TerrainCell
{
    public Vector2Int Coordinate;
    public TerrainKind Kind;
    public int Variant;
    public int TransitionMask;
    public TerrainKind TransitionKind;
}

/// <summary>Generates deterministic terrain regions from seeded Perlin noise.</summary>
public sealed class MapGenerator
{
    private static readonly Vector2Int[] NeighborDirections =
    {
        new Vector2Int(-1, 0),
        new Vector2Int(1, 0),
        new Vector2Int(0, -1),
        new Vector2Int(0, 1)
    };

    private readonly Milestone1Config config;

    public MapGenerator(Milestone1Config config)
    {
        this.config = config ?? throw new ArgumentNullException(nameof(config));
    }

    public TerrainCell[] Generate()
    {
        ValidateConfig();
        int size = config.mapSize;
        TerrainCell[] cells = new TerrainCell[size * size];
        var noiseRandom = new System.Random(config.seed);
        float offsetX = noiseRandom.Next(0, 100000);
        float offsetY = noiseRandom.Next(0, 100000);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float broad = Mathf.PerlinNoise(
                    (x + offsetX) * config.noiseScale,
                    (y + offsetY) * config.noiseScale);
                float detail = Mathf.PerlinNoise(
                    (x + offsetX + 31.7f) * config.noiseScale * 2.3f,
                    (y + offsetY + 17.1f) * config.noiseScale * 2.3f);
                float noise = Mathf.Lerp(broad, detail, config.noiseDetailMix);
                TerrainKind kind = noise >= config.rockThreshold
                    ? TerrainKind.Rock
                    : noise >= config.grassThreshold ? TerrainKind.Grass : TerrainKind.Ash;
                cells[y * size + x] = new TerrainCell
                {
                    Coordinate = new Vector2Int(x, y),
                    Kind = kind,
                    TransitionKind = kind
                };
            }
        }

        var variantRandom = new System.Random(unchecked(config.seed ^ 0x5f3759df));
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int index = y * size + x;
                TerrainCell cell = cells[index];
                cell.Variant = variantRandom.Next(0, 1000000);
                for (int directionIndex = 0; directionIndex < NeighborDirections.Length; directionIndex++)
                {
                    Vector2Int neighborCoordinate = cell.Coordinate + NeighborDirections[directionIndex];
                    if (neighborCoordinate.x < 0 || neighborCoordinate.y < 0 ||
                        neighborCoordinate.x >= size || neighborCoordinate.y >= size)
                    {
                        continue;
                    }

                    TerrainKind neighborKind = cells[neighborCoordinate.y * size + neighborCoordinate.x].Kind;
                    if (neighborKind == cell.Kind)
                    {
                        continue;
                    }

                    cell.TransitionMask |= 1 << directionIndex;
                    if (cell.TransitionKind == cell.Kind)
                    {
                        cell.TransitionKind = neighborKind;
                    }
                }

                cells[index] = cell;
            }
        }

        GameLogger.Info($"Map generated: {size}x{size}, seed {config.seed}");
        return cells;
    }

    private void ValidateConfig()
    {
        if (config.mapSize < 3)
        {
            throw new ArgumentException("Map size must be at least 3.");
        }

        if (config.grassThreshold >= config.rockThreshold)
        {
            throw new ArgumentException("Grass threshold must be lower than rock threshold.");
        }

        if (config.tileWidth <= 0 || config.tileHeight <= 0)
        {
            throw new ArgumentException("Tile dimensions must be positive.");
        }
    }
}
