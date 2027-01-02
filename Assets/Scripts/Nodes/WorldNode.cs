using System;
using UnityEngine;

/// <summary>Visual node or landmark anchored at its grid cell; collision stays in WorldCollision.</summary>
public sealed class WorldNode : MonoBehaviour
{
    public NodePlacement Placement { get; private set; }

    public void Initialize(NodePlacement placement, Milestone1Config config)
    {
        Placement = placement ?? throw new ArgumentNullException(nameof(placement));
        if (config == null)
        {
            throw new ArgumentNullException(nameof(config));
        }

        string objectKind = placement.Definition.kind == NodeKind.Altar ? "Altar" : "Node";
        name = $"{objectKind}_{placement.Definition.nodeId}_{placement.Cell.x}_{placement.Cell.y}";
        transform.position = IsoMath.GridToWorld(
            new Vector2(placement.Cell.x, placement.Cell.y), config.tileWidth, config.tileHeight);
        Sprite sprite = ArtLibrary.Get(placement.Definition.GetSpriteResource(placement.SpriteIndex));
        var visual = new GameObject("Sprite");
        visual.transform.SetParent(transform, false);
        var renderer = visual.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingLayerName = "World";
        renderer.sortingOrder = IsoMath.DepthOrder(new Vector2(placement.Cell.x, placement.Cell.y));
        // The root is the foot/base point; the supplied sprite extends upward.
        visual.transform.localPosition = new Vector3(0f, sprite.bounds.size.y * 0.5f, 0f);
    }
}
