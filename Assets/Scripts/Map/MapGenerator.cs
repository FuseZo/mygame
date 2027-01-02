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

/// <summary>
/// Generates deterministic terrain with seeded Perlin weights and a WFC
/// observation pass. Perlin supplies the weights; WFC supplies the final cells.
/// </summary>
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
        float[][] weights = BuildTerrainWeights(size);
        int attempts = Mathf.Max(1, config.wfcAttempts);
        int relaxedStart = Mathf.Max(1, attempts - 2);

        for (int attempt = 0; attempt < attempts; attempt++)
        {
            // The last two attempts relax only the hard adjacency rule. The
            // Perlin weights and WFC observation process remain deterministic.
            bool relaxed = attempt >= relaxedStart;
            int[] compatibility = CreateTerrainCompatibility(relaxed);
            int attemptSeed = unchecked(config.seed + attempt * 1013904223);
            try
            {
                var solver = new WfcSolver(size, size, weights, compatibility, attemptSeed);
                while (!solver.IsComplete)
                {
                    if (!solver.CollapseNext(out int observedIndex, out int observedSymbol))
                    {
                        break;
                    }
                }

                if (!solver.IsComplete)
                {
                    continue;
                }

                TerrainCell[] cells = BuildCells(solver.GetValues(), size);
                GameLogger.Info(
                    $"Map generated: {size}x{size}, seed {config.seed}, Perlin + WFC " +
                    $"(attempt {attempt + 1}{(relaxed ? ", relaxed adjacency" : string.Empty)})");
                return cells;
            }
            catch (InvalidOperationException exception)
            {
                // A contradictory observation is a seed/attempt failure, not a
                // partially valid map. Try the next deterministic attempt.
                GameLogger.Warning($"WFC terrain attempt {attempt + 1} failed: {exception.Message}");
            }
        }

        throw new InvalidOperationException(
            $"WFC could not generate a complete {size}x{size} terrain after {attempts} deterministic attempts.");
    }

    private float[][] BuildTerrainWeights(int size)
    {
        var noiseRandom = new System.Random(config.seed);
        float offsetX = noiseRandom.Next(0, 100000);
        float offsetY = noiseRandom.Next(0, 100000);
        var weights = new float[size * size][];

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

                // Keep every terrain symbol possible. The noise and thresholds
                // influence probability rather than directly choosing a tile.
                float ash = Mathf.Max(0.05f, 1f - noise);
                float grass = Mathf.Max(0.05f, 1f - Mathf.Abs(noise - 0.5f) * 2f);
                float rock = Mathf.Max(0.05f, noise);
                if (noise < config.grassThreshold)
                {
                    ash += 1.5f;
                }
                else if (noise < config.rockThreshold)
                {
                    grass += 1.5f;
                }
                else
                {
                    rock += 1.5f;
                }

                weights[y * size + x] = new[] { ash, grass, rock };
            }
        }

        return weights;
    }

    private static int[] CreateTerrainCompatibility(bool relaxed)
    {
        const int ash = 1 << (int)TerrainKind.Ash;
        const int grass = 1 << (int)TerrainKind.Grass;
        const int rock = 1 << (int)TerrainKind.Rock;
        const int all = ash | grass | rock;
        if (relaxed)
        {
            return new[] { all, all, all };
        }

        // Ash can border any biome. Grass and Rock use Ash as an intermediate
        // biome instead of producing an abrupt direct Grass/Rock boundary.
        return new[] { all, ash | grass, ash | rock };
    }

    private TerrainCell[] BuildCells(int[] symbols, int size)
    {
        var cells = new TerrainCell[size * size];
        for (int index = 0; index < symbols.Length; index++)
        {
            int x = index % size;
            int y = index / size;
            cells[index] = new TerrainCell
            {
                Coordinate = new Vector2Int(x, y),
                Kind = (TerrainKind)symbols[index],
                TransitionKind = (TerrainKind)symbols[index]
            };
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

        if (config.wfcAttempts < 1)
        {
            throw new ArgumentException("WFC attempts must be at least one.");
        }
    }
}
