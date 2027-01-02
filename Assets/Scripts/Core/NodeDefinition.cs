using System;
using UnityEngine;

public enum NodeKind
{
    Tree = 0,
    Rock = 1,
    Ore = 2,
    // Altar is a visual/collision landmark only. It deliberately has no
    // fuel, refill, gathering, or other gameplay state.
    Altar = 3
}

[CreateAssetMenu(menuName = "Sundered Crusade/Node Definition")]
public sealed class NodeDefinition : ScriptableObject
{
    public string nodeId = "Node";
    public NodeKind kind;
    [Min(0)] public int spawnCount;
    [Min(0.1f)] public float minDistance = 1.6f;
    [Min(0.05f)] public float collisionRadius = 0.3f;
    public string[] spriteResources = new string[0];

    public string GetSpriteResource(int index)
    {
        if (spriteResources == null || spriteResources.Length == 0)
        {
            throw new InvalidOperationException($"Node {nodeId} has no sprite resources.");
        }

        return spriteResources[Mathf.Abs(index) % spriteResources.Length];
    }
}
