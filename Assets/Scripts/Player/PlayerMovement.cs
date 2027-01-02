using System;
using UnityEngine;

/// <summary>Four-direction isometric movement, collision, and supplied-sprite animation.</summary>
public sealed class PlayerMovement : MonoBehaviour
{
    private Milestone1Config config;
    private WorldCollision collision;
    private SpriteRenderer spriteRenderer;
    private EliasDirectionSet directionSet;
    private int directionIndex = 2;
    private int walkFrame;
    private float frameClock;

    public Vector2 GridPosition => config == null
        ? Vector2.zero
        : IsoMath.WorldToGrid(transform.position, config.tileWidth, config.tileHeight);

    public Vector2Int CurrentCell => Vector2Int.FloorToInt(GridPosition);

    public void Initialize(Milestone1Config config, WorldCollision collision)
    {
        this.config = config ?? throw new ArgumentNullException(nameof(config));
        this.collision = collision ?? throw new ArgumentNullException(nameof(collision));
        if (config.terrainPalette == null)
        {
            throw new InvalidOperationException("The config has no terrain palette.");
        }

        name = "Elias";
        transform.position = IsoMath.GridToWorld(
            config.playerSpawn, config.tileWidth, config.tileHeight);
        var visual = new GameObject("EliasSprite");
        visual.transform.SetParent(transform, false);
        spriteRenderer = visual.AddComponent<SpriteRenderer>();
        spriteRenderer.sortingLayerName = "World";
        SetDirection(2); // SouthWest: the supplied walking direction.
        UpdateAnimation(false);
        UpdateDepth();
        GameLogger.Info($"Player spawned at grid {config.playerSpawn}");
    }

    private void Update()
    {
        if (config == null || collision == null || spriteRenderer == null)
        {
            return;
        }

        Vector2Int direction = ReadDirection();
        bool moving = false;
        if (direction != Vector2Int.zero)
        {
            int requestedDirection = DirectionIndex(direction);
            if (requestedDirection != directionIndex)
            {
                SetDirection(requestedDirection);
            }

            Vector2 worldDirection = IsoMath.GridToWorld(
                new Vector2(direction.x, direction.y), config.tileWidth, config.tileHeight);
            worldDirection.Normalize();
            moving = TryMove(worldDirection * config.playerMoveSpeed * Time.deltaTime);
        }

        UpdateAnimation(moving);
        UpdateDepth();
    }

    private static Vector2Int ReadDirection()
    {
        // Screen-relative controls. These grid diagonals project to screen
        // up/right/down/left with the 64x32 isometric transform.
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))
        {
            return new Vector2Int(-1, -1); // Screen up.
        }

        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow))
        {
            return new Vector2Int(1, -1); // Screen right.
        }

        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))
        {
            return new Vector2Int(1, 1); // Screen down.
        }

        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))
        {
            return new Vector2Int(-1, 1); // Screen left.
        }

        return Vector2Int.zero;
    }

    private static int DirectionIndex(Vector2Int direction)
    {
        // Keep the supplied sprite sets associated with their original keys.
        // Movement is screen-relative; the sprites remain the four supplied sets.
        if (direction == new Vector2Int(-1, -1))
        {
            return 0; // W/Up: NorthWest sprite set.
        }

        if (direction == new Vector2Int(1, -1))
        {
            return 1; // D/Right: NorthEast sprite set.
        }

        if (direction == new Vector2Int(-1, 1))
        {
            return 2; // A/Left: SouthWest sprite set.
        }

        if (direction == new Vector2Int(1, 1))
        {
            return 3; // S/Down: SouthEast sprite set.
        }

        throw new ArgumentOutOfRangeException(nameof(direction), direction, "Not a screen-relative movement direction");
    }

    private bool TryMove(Vector2 delta)
    {
        if (delta.sqrMagnitude <= 0.000001f)
        {
            return true;
        }

        // Small substeps prevent tunneling through a node at low frame rates.
        int steps = Mathf.Max(1, Mathf.CeilToInt(delta.magnitude / (config.tileWidth * 0.08f)));
        Vector2 step = delta / steps;
        for (int index = 0; index < steps; index++)
        {
            Vector2 next = new Vector2(transform.position.x, transform.position.y) + step;
            Vector2 grid = IsoMath.WorldToGrid(next, config.tileWidth, config.tileHeight);
            if (!collision.CanStandAt(grid, config.playerCollisionRadius))
            {
                GameLogger.Info($"Collision blocked player at grid {grid}");
                return false;
            }

            transform.position = new Vector3(next.x, next.y, 0f);
        }

        return true;
    }

    private void SetDirection(int index)
    {
        directionIndex = index;
        directionSet = config.terrainPalette.GetEliasDirection(index);
        walkFrame = 0;
        frameClock = 0f;
    }

    private void UpdateAnimation(bool moving)
    {
        if (directionSet == null || spriteRenderer == null)
        {
            return;
        }

        if (!moving)
        {
            walkFrame = 0;
            frameClock = 0f;
            spriteRenderer.sprite = ArtLibrary.Get(directionSet.idleResource);
            UpdateVisualOffset();
            return;
        }

        string[] walkResources = directionSet.walkResources;
        if (walkResources == null || walkResources.Length == 0)
        {
            spriteRenderer.sprite = ArtLibrary.Get(directionSet.idleResource);
            return;
        }

        frameClock += Time.deltaTime;
        float frameDuration = 1f / Mathf.Max(0.1f, config.playerAnimationFramesPerSecond);
        while (frameClock >= frameDuration)
        {
            frameClock -= frameDuration;
            walkFrame = (walkFrame + 1) % walkResources.Length;
        }

        spriteRenderer.sprite = ArtLibrary.Get(walkResources[walkFrame]);
        UpdateVisualOffset();
    }

    private void UpdateVisualOffset()
    {
        if (spriteRenderer != null && spriteRenderer.sprite != null)
        {
            spriteRenderer.transform.localPosition = new Vector3(0f, spriteRenderer.sprite.bounds.size.y * 0.5f, 0f);
        }
    }

    private void UpdateDepth()
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.sortingOrder = IsoMath.DepthOrder(GridPosition);
        }
    }
}
