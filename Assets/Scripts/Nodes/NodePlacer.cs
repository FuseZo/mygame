using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Deterministic grid-cell Poisson-disk sampling for all node types.</summary>
public sealed class NodePlacer
{
    private readonly Milestone1Config config;
    private readonly WorldCollision collision;

    public NodePlacer(Milestone1Config config, WorldCollision collision)
    {
        this.config = config ?? throw new ArgumentNullException(nameof(config));
        this.collision = collision ?? throw new ArgumentNullException(nameof(collision));
    }

    public List<NodePlacement> Generate()
    {
        if (config.nodeDefinitions == null)
        {
            throw new InvalidOperationException("The config has no node definition array.");
        }

        var placements = new List<NodePlacement>();
        var random = new System.Random(unchecked(config.seed + 7919));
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

            int placed = 0;
            for (int attempt = 0; attempt < config.placementAttempts && placed < definition.spawnCount; attempt++)
            {
                var candidate = new Vector2Int(
                    random.Next(1, config.mapSize - 1),
                    random.Next(1, config.mapSize - 1));
                if (collision.IsCellOccupied(candidate))
                {
                    continue;
                }

                Vector2 candidatePosition = new Vector2(candidate.x, candidate.y);
                if (Vector2.Distance(candidatePosition, config.playerSpawn) < config.spawnClearRadius)
                {
                    continue;
                }

                float requiredDistance = Mathf.Max(config.nodeMinDistance, definition.minDistance);
                bool tooClose = false;
                foreach (NodePlacement existing in placements)
                {
                    Vector2 existingPosition = new Vector2(existing.Cell.x, existing.Cell.y);
                    float pairDistance = Mathf.Max(requiredDistance, existing.Definition.minDistance);
                    if ((candidatePosition - existingPosition).sqrMagnitude < pairDistance * pairDistance)
                    {
                        tooClose = true;
                        break;
                    }
                }

                if (tooClose)
                {
                    continue;
                }

                int spriteIndex = random.Next(definition.spriteResources.Length);
                var placement = new NodePlacement(definition, candidate, spriteIndex);
                placements.Add(placement);
                collision.Register(placement);
                placed++;
                GameLogger.Info($"Node placed: {definition.nodeId} at {candidate}, variant {spriteIndex}");
            }

            if (placed < definition.spawnCount)
            {
                GameLogger.Warning(
                    $"Node {definition.nodeId}: placed {placed}/{definition.spawnCount} after {config.placementAttempts} attempts");
            }
        }

        GameLogger.Info($"Poisson-disk placement complete: {placements.Count} nodes");
        return placements;
    }
}
