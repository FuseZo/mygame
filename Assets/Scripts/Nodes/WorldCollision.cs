using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class NodePlacement
{
    public NodeDefinition Definition { get; }
    public Vector2Int Cell { get; }
    public int SpriteIndex { get; }

    public NodePlacement(NodeDefinition definition, Vector2Int cell, int spriteIndex)
    {
        Definition = definition ?? throw new ArgumentNullException(nameof(definition));
        Cell = cell;
        SpriteIndex = spriteIndex;
    }
}

/// <summary>Owns regular-node and visual-landmark occupancy and continuous player collision queries.</summary>
public sealed class WorldCollision
{
    private readonly Milestone1Config config;
    private readonly List<NodePlacement> nodes = new List<NodePlacement>();
    private readonly HashSet<Vector2Int> occupiedCells = new HashSet<Vector2Int>();

    public WorldCollision(Milestone1Config config)
    {
        this.config = config ?? throw new ArgumentNullException(nameof(config));
    }

    public IReadOnlyList<NodePlacement> Nodes => nodes;

    public void Register(NodePlacement node)
    {
        if (node == null)
        {
            throw new ArgumentNullException(nameof(node));
        }

        if (!occupiedCells.Add(node.Cell))
        {
            throw new InvalidOperationException($"Two nodes occupy cell {node.Cell}.");
        }

        nodes.Add(node);
    }

    public bool IsCellOccupied(Vector2Int cell)
    {
        return occupiedCells.Contains(cell);
    }

    public bool CanStandAt(Vector2 gridPosition, float playerRadius)
    {
        float margin = config.playerMapMargin;
        float maximum = config.mapSize - 1 - margin;
        if (gridPosition.x < margin || gridPosition.y < margin ||
            gridPosition.x > maximum || gridPosition.y > maximum)
        {
            return false;
        }

        foreach (NodePlacement node in nodes)
        {
            float radius = playerRadius + node.Definition.collisionRadius;
            Vector2 nodePosition = new Vector2(node.Cell.x, node.Cell.y);
            if ((gridPosition - nodePosition).sqrMagnitude < radius * radius)
            {
                return false;
            }
        }

        return true;
    }
}
