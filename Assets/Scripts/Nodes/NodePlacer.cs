using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Deterministic WFC layout with Poisson-disk-style exclusion zones. Perlin
/// weights and the generated terrain bias feature placement; exact quotas are
/// enforced before any placement is registered with collision.
/// </summary>
public sealed class NodePlacer
{
    private const int OpenSymbol = 0;
    private const int TreeSymbol = 1;
    private const int RockSymbol = 2;
    private const int OreSymbol = 3;
    private const int AltarSymbol = 4;
    private const int LayoutSymbolCount = 5;

    private readonly Milestone1Config config;
    private readonly WorldCollision collision;

    public NodePlacer(Milestone1Config config, WorldCollision collision)
    {
        this.config = config ?? throw new ArgumentNullException(nameof(config));
        this.collision = collision ?? throw new ArgumentNullException(nameof(collision));
    }

    public List<NodePlacement> Generate()
    {
        return Generate(null);
    }

    public List<NodePlacement> Generate(TerrainCell[] cells)
    {
        ValidateCellArray(cells);
        NodeDefinition[] definitions = ValidateDefinitions();
        int attempts = Mathf.Max(1, config.wfcAttempts);
        string lastFailure = "no compatible layout";

        for (int attempt = 0; attempt < attempts; attempt++)
        {
            lastFailure = "WFC could not satisfy quotas and exclusion zones";
            List<NodePlacement> completed = null;
            try
            {
                completed = TryGenerate(cells, definitions, attempt);
            }
            catch (InvalidOperationException exception)
            {
                lastFailure = exception.Message;
            }

            if (completed != null)
            {
                // Register only a complete layout. A failed WFC attempt must
                // not leave occupancy behind for the next attempt.
                foreach (NodePlacement placement in completed)
                {
                    collision.Register(placement);
                }

                LogPlacements(completed, attempt + 1);
                return completed;
            }

            GameLogger.Warning($"WFC layout attempt {attempt + 1} failed: {lastFailure}");
        }

        throw new InvalidOperationException(
            $"WFC layout failed after {attempts} deterministic attempts: {lastFailure}");
    }

    private List<NodePlacement> TryGenerate(
        TerrainCell[] cells,
        NodeDefinition[] definitions,
        int attempt)
    {
        float[][] weights = BuildLayoutWeights(cells);
        int open = 1 << OpenSymbol;
        int all = (1 << LayoutSymbolCount) - 1;
        // Open is compatible with everything. A feature can only be next to
        // Open; NodePlacer adds the larger diagonal/distance exclusion zones.
        int[] compatibility = { all, open, open, open, open };
        int attemptSeed = unchecked(config.seed + 7919 + attempt * 1013904223);
        var solver = new WfcSolver(config.mapSize, config.mapSize, weights, compatibility, attemptSeed);
        var placedIndices = new List<int>();
        var placedSymbols = new List<int>();
        float clearRadius = GetClearRadius(definitions);

        int altarIndex = solver.CollapseBest(AltarSymbol);
        if (altarIndex < 0 || !ClearAround(solver, altarIndex, clearRadius))
        {
            return null;
        }

        placedIndices.Add(altarIndex);
        placedSymbols.Add(AltarSymbol);

        int[] remaining =
        {
            definitions[TreeSymbol].spawnCount,
            definitions[RockSymbol].spawnCount,
            definitions[OreSymbol].spawnCount
        };
        int[] symbols = { TreeSymbol, RockSymbol, OreSymbol };
        int totalRemaining = remaining[0] + remaining[1] + remaining[2];
        var symbolRandom = new System.Random(
            unchecked(config.seed + 104729 + attempt * 1013904223));

        while (totalRemaining > 0)
        {
            int symbol = ChooseRemainingSymbol(symbols, remaining, totalRemaining, symbolRandom);
            int index = solver.CollapseBest(symbol);
            if (index < 0 || !ClearAround(solver, index, clearRadius))
            {
                return null;
            }

            placedIndices.Add(index);
            placedSymbols.Add(symbol);
            int symbolSlot = Array.IndexOf(symbols, symbol);
            remaining[symbolSlot]--;
            totalRemaining--;
        }

        // Finish the layout with Open observations. Open is compatible with
        // every symbol, so this completes WFC without creating extra features.
        for (int index = 0; index < config.mapSize * config.mapSize; index++)
        {
            if (!solver.IsCollapsed(index) && !solver.Collapse(index, OpenSymbol))
            {
                return null;
            }
        }

        if (!solver.IsComplete)
        {
            return null;
        }

        var occupied = new bool[config.mapSize * config.mapSize];
        for (int index = 0; index < placedIndices.Count; index++)
        {
            int cellIndex = placedIndices[index];
            if (cellIndex < 0 || cellIndex >= occupied.Length || occupied[cellIndex])
            {
                return null;
            }

            if (!solver.IsCollapsed(cellIndex) || solver.GetValue(cellIndex) != placedSymbols[index])
            {
                return null;
            }

            int x = cellIndex % config.mapSize;
            int y = cellIndex / config.mapSize;
            if (x == 0 || y == 0 || x == config.mapSize - 1 || y == config.mapSize - 1)
            {
                return null;
            }

            float spawnX = x - config.playerSpawn.x;
            float spawnY = y - config.playerSpawn.y;
            if (spawnX * spawnX + spawnY * spawnY <
                config.spawnClearRadius * config.spawnClearRadius)
            {
                return null;
            }

            for (int previous = 0; previous < index; previous++)
            {
                int otherIndex = placedIndices[previous];
                int otherX = otherIndex % config.mapSize;
                int otherY = otherIndex / config.mapSize;
                float dx = x - otherX;
                float dy = y - otherY;
                if (dx * dx + dy * dy < clearRadius * clearRadius)
                {
                    return null;
                }
            }

            occupied[cellIndex] = true;
        }

        // Open is always a possible fallback in this layout. Nevertheless,
        // verify that propagation did not create an unrequested feature.
        for (int index = 0; index < occupied.Length; index++)
        {
            if (solver.IsCollapsed(index) && solver.GetValue(index) != OpenSymbol && !occupied[index])
            {
                return null;
            }
        }

        int[] expectedCounts =
        {
            definitions[TreeSymbol].spawnCount,
            definitions[RockSymbol].spawnCount,
            definitions[OreSymbol].spawnCount,
            1
        };
        int[] actualCounts = new int[4];
        for (int index = 0; index < placedSymbols.Count; index++)
        {
            int symbol = placedSymbols[index];
            if (symbol == TreeSymbol)
            {
                actualCounts[0]++;
            }
            else if (symbol == RockSymbol)
            {
                actualCounts[1]++;
            }
            else if (symbol == OreSymbol)
            {
                actualCounts[2]++;
            }
            else if (symbol == AltarSymbol)
            {
                actualCounts[3]++;
            }
        }

        for (int index = 0; index < expectedCounts.Length; index++)
        {
            if (actualCounts[index] != expectedCounts[index])
            {
                return null;
            }
        }

        var placements = new List<NodePlacement>();
        var spriteRandom = new System.Random(unchecked(config.seed ^ 0x27d4eb2f));
        for (int index = 0; index < placedIndices.Count; index++)
        {
            int cellIndex = placedIndices[index];
            int symbol = placedSymbols[index];
            NodeDefinition definition = definitions[symbol];
            int spriteIndex = spriteRandom.Next(definition.spriteResources.Length);
            var cell = new Vector2Int(cellIndex % config.mapSize, cellIndex / config.mapSize);
            placements.Add(new NodePlacement(definition, cell, spriteIndex));
        }

        return placements;
    }

    private float[][] BuildLayoutWeights(TerrainCell[] cells)
    {
        var noiseRandom = new System.Random(unchecked(config.seed ^ 0x68bc21eb));
        float offsetX = noiseRandom.Next(0, 100000);
        float offsetY = noiseRandom.Next(0, 100000);
        var weights = new float[config.mapSize * config.mapSize][];

        for (int y = 0; y < config.mapSize; y++)
        {
            for (int x = 0; x < config.mapSize; x++)
            {
                int index = y * config.mapSize + x;
                bool border = x == 0 || y == 0 || x == config.mapSize - 1 || y == config.mapSize - 1;
                float spawnX = x - config.playerSpawn.x;
                float spawnY = y - config.playerSpawn.y;
                bool spawnClear = spawnX * spawnX + spawnY * spawnY <
                    config.spawnClearRadius * config.spawnClearRadius;
                if (border || spawnClear)
                {
                    // A single Open possibility is intentionally collapsed by
                    // the solver, reserving the border and player clearing.
                    weights[index] = new float[LayoutSymbolCount];
                    weights[index][OpenSymbol] = 1f;
                    continue;
                }

                TerrainKind kind = cells != null && cells.Length > 0
                    ? cells[index].Kind
                    : TerrainKind.Ash;
                float noise = Mathf.PerlinNoise(
                    (x + offsetX) * config.noiseScale * 1.7f,
                    (y + offsetY) * config.noiseScale * 1.7f);
                float variation = 0.35f + noise * 1.3f;
                float tree = kind == TerrainKind.Grass ? 1.25f : kind == TerrainKind.Ash ? 0.80f : 0.06f;
                float rock = kind == TerrainKind.Rock ? 1.25f : kind == TerrainKind.Ash ? 0.65f : 0.06f;
                float ore = kind == TerrainKind.Rock ? 1.00f : kind == TerrainKind.Ash ? 0.55f : 0.06f;
                float altar = kind == TerrainKind.Rock ? 0.08f : kind == TerrainKind.Grass ? 0.90f : 0.75f;
                weights[index] = new[]
                {
                    1f,
                    tree * variation,
                    rock * variation,
                    ore * variation,
                    altar * variation
                };
            }
        }

        return weights;
    }

    private static int ChooseRemainingSymbol(
        int[] symbols,
        int[] remaining,
        int totalRemaining,
        System.Random random)
    {
        float roll = (float)random.NextDouble() * totalRemaining;
        for (int index = 0; index < symbols.Length; index++)
        {
            if (remaining[index] <= 0)
            {
                continue;
            }

            roll -= remaining[index];
            if (roll <= 0f)
            {
                return symbols[index];
            }
        }

        for (int index = symbols.Length - 1; index >= 0; index--)
        {
            if (remaining[index] > 0)
            {
                return symbols[index];
            }
        }

        throw new InvalidOperationException("No node quota remains.");
    }

    private float GetClearRadius(NodeDefinition[] definitions)
    {
        float radius = config.nodeMinDistance;
        foreach (NodeDefinition definition in definitions)
        {
            if (definition != null)
            {
                radius = Mathf.Max(radius, definition.minDistance);
            }
        }

        return Mathf.Max(0f, radius);
    }

    /// <summary>
    /// Reserves all cells closer than the configured Poisson-disk radius. The
    /// center is skipped because it is the newly observed feature itself.
    /// </summary>
    private bool ClearAround(WfcSolver solver, int centerIndex, float radius)
    {
        int mapSize = config.mapSize;
        int centerX = centerIndex % mapSize;
        int centerY = centerIndex / mapSize;
        int reach = Mathf.CeilToInt(radius);
        float radiusSquared = radius * radius;
        for (int y = Mathf.Max(0, centerY - reach); y <= Mathf.Min(mapSize - 1, centerY + reach); y++)
        {
            for (int x = Mathf.Max(0, centerX - reach); x <= Mathf.Min(mapSize - 1, centerX + reach); x++)
            {
                if (x == centerX && y == centerY)
                {
                    continue;
                }

                float dx = x - centerX;
                float dy = y - centerY;
                if (dx * dx + dy * dy >= radiusSquared)
                {
                    continue;
                }

                int index = y * mapSize + x;
                if (solver.IsCollapsed(index))
                {
                    if (solver.GetValue(index) != OpenSymbol)
                    {
                        return false;
                    }

                    continue;
                }

                if (!solver.Collapse(index, OpenSymbol))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private NodeDefinition[] ValidateDefinitions()
    {
        if (config.nodeDefinitions == null)
        {
            throw new InvalidOperationException("The config has no node definition array.");
        }

        var definitions = new NodeDefinition[LayoutSymbolCount];
        foreach (NodeDefinition definition in config.nodeDefinitions)
        {
            if (definition == null)
            {
                continue;
            }

            if (definition.spriteResources == null || definition.spriteResources.Length == 0)
            {
                throw new InvalidOperationException($"Node {definition.nodeId} has no sprites.");
            }

            int symbol;
            switch (definition.kind)
            {
                case NodeKind.Tree:
                    symbol = TreeSymbol;
                    break;
                case NodeKind.Rock:
                    symbol = RockSymbol;
                    break;
                case NodeKind.Ore:
                    symbol = OreSymbol;
                    break;
                case NodeKind.Altar:
                    symbol = AltarSymbol;
                    break;
                default:
                    throw new InvalidOperationException($"Unknown node kind: {definition.kind}");
            }

            if (definitions[symbol] != null)
            {
                throw new InvalidOperationException($"Duplicate definition for {definition.kind}.");
            }

            if (definition.spawnCount < 0)
            {
                throw new InvalidOperationException($"Node {definition.nodeId} has a negative spawn count.");
            }

            definitions[symbol] = definition;
        }

        for (int symbol = TreeSymbol; symbol <= AltarSymbol; symbol++)
        {
            if (definitions[symbol] == null)
            {
                throw new InvalidOperationException($"Missing WFC layout definition for symbol {symbol}.");
            }
        }

        if (definitions[AltarSymbol].spawnCount != 1)
        {
            throw new InvalidOperationException("The altar definition must have spawnCount 1.");
        }

        return definitions;
    }

    private void ValidateCellArray(TerrainCell[] cells)
    {
        if (cells != null && cells.Length != 0 && cells.Length != config.mapSize * config.mapSize)
        {
            throw new ArgumentException("Terrain cells must match the configured map size.", nameof(cells));
        }
    }

    private void LogPlacements(List<NodePlacement> placements, int attempt)
    {
        int regularNodes = 0;
        int altars = 0;
        foreach (NodePlacement placement in placements)
        {
            if (placement.Definition.kind == NodeKind.Altar)
            {
                altars++;
                GameLogger.Info($"WFC altar placed at {placement.Cell}, variant {placement.SpriteIndex}");
            }
            else
            {
                regularNodes++;
                GameLogger.Info(
                    $"WFC node placed: {placement.Definition.nodeId} at {placement.Cell}, " +
                    $"variant {placement.SpriteIndex}");
            }
        }

        GameLogger.Info(
            $"WFC layout complete: {regularNodes} nodes + {altars} altar " +
            $"(attempt {attempt}, Poisson-disk exclusion zones)");
    }
}
