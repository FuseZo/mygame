using UnityEngine;

/// <summary>Conversions for a 64x32 isometric tile grid.</summary>
public static class IsoMath
{
    public static Vector2 GridToWorld(Vector2 grid, int tileWidth, int tileHeight)
    {
        return new Vector2(
            (grid.x - grid.y) * (tileWidth * 0.5f),
            -(grid.x + grid.y) * (tileHeight * 0.5f));
    }

    public static Vector2 GridToWorld(Vector2Int grid, int tileWidth, int tileHeight)
    {
        return GridToWorld(new Vector2(grid.x, grid.y), tileWidth, tileHeight);
    }

    public static Vector2 WorldToGrid(Vector2 world, int tileWidth, int tileHeight)
    {
        float horizontal = world.x / (tileWidth * 0.5f);
        float vertical = -world.y / (tileHeight * 0.5f);
        return new Vector2((horizontal + vertical) * 0.5f, (vertical - horizontal) * 0.5f);
    }

    public static Vector2 WorldToGrid(Vector3 world, int tileWidth, int tileHeight)
    {
        return WorldToGrid(new Vector2(world.x, world.y), tileWidth, tileHeight);
    }

    /// <summary>
    /// Larger x+y values are nearer the viewer. The fractional component lets
    /// a moving player sort correctly between node cells.
    /// </summary>
    public static int DepthOrder(Vector2 grid)
    {
        int order = Mathf.RoundToInt((grid.x + grid.y) * 100f);
        return Mathf.Clamp(order, -32768, 32767);
    }

    public static int DepthOrder(Vector2Int grid)
    {
        return DepthOrder(new Vector2(grid.x, grid.y));
    }
}
