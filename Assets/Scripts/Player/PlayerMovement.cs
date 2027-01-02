using System;
using UnityEngine;

/// <summary>Eight-direction isometric movement, collision, and Elias sprite animation.</summary>
public sealed class PlayerMovement : MonoBehaviour
{
    private Milestone1Config config;
    private WorldCollision collision;
    private SpriteRenderer spriteRenderer;
    private EliasDirectionSet directionSet;
    private string directionName = "SouthWest";
    private int walkFrame;
    private float frameClock;

    public Vector2 GridPosition => config == null
        ? Vector2.zero
        : IsoMath.WorldToGrid(transform.position, config.tileWidth, config.tileHeight);

    public Vector2Int CurrentCell => Vector2Int.FloorToInt(GridPosition);

    public string CurrentDirection => directionName;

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
        SetDirection("SouthWest"); // Keep the supplied base set for the initial pose.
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

        Vector2Int gridDirection = ReadDirection();
        bool moving = false;
        if (gridDirection != Vector2Int.zero)
        {
            string requestedDirection = DirectionName(gridDirection);
            if (requestedDirection != directionName)
            {
                SetDirection(requestedDirection);
            }

            Vector2 worldDirection = IsoMath.GridToWorld(
                gridDirection, config.tileWidth, config.tileHeight);
            worldDirection.Normalize();
            moving = TryMove(worldDirection * config.playerMoveSpeed * Time.deltaTime);
        }

        UpdateAnimation(moving);
        UpdateDepth();
    }

    private static Vector2Int ReadDirection()
    {
        // Read screen axes first. This makes opposite keys cancel even when
        // both a WASD key and its arrow-key alias are held at the same time.
        bool up = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow);
        bool right = Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow);
        bool down = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);
        bool left = Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow);
        return DirectionFromScreen(up, right, down, left);
    }

    internal static Vector2Int DirectionFromScreen(bool up, bool right, bool down, bool left)
    {
        int horizontal = (right ? 1 : 0) - (left ? 1 : 0);
        int vertical = (up ? 1 : 0) - (down ? 1 : 0);

        // These vectors are the eight isometric grid directions. Adjacent
        // screen keys combine to the corresponding diagonal grid direction.
        if (vertical > 0)
        {
            if (horizontal < 0)
            {
                return new Vector2Int(-1, 0); // W+A: screen up-left.
            }

            if (horizontal > 0)
            {
                return new Vector2Int(0, -1); // W+D: screen up-right.
            }

            return new Vector2Int(-1, -1); // W: screen up.
        }

        if (vertical < 0)
        {
            if (horizontal > 0)
            {
                return new Vector2Int(1, 0); // S+D: screen down-right.
            }

            if (horizontal < 0)
            {
                return new Vector2Int(0, 1); // S+A: screen down-left.
            }

            return new Vector2Int(1, 1); // S: screen down.
        }

        if (horizontal > 0)
        {
            return new Vector2Int(1, -1); // D: screen right.
        }

        if (horizontal < 0)
        {
            return new Vector2Int(-1, 1); // A: screen left.
        }

        // A+D and W+S (including their arrow aliases) cancel to zero.
        return Vector2Int.zero;
    }

    internal static string DirectionName(Vector2Int direction)
    {
        if (direction == new Vector2Int(-1, -1))
        {
            return "North";
        }

        if (direction == new Vector2Int(0, -1))
        {
            return "NorthEast";
        }

        if (direction == new Vector2Int(1, -1))
        {
            return "East";
        }

        if (direction == new Vector2Int(1, 0))
        {
            return "SouthEast";
        }

        if (direction == new Vector2Int(1, 1))
        {
            return "South";
        }

        if (direction == new Vector2Int(0, 1))
        {
            return "SouthWest";
        }

        if (direction == new Vector2Int(-1, 1))
        {
            return "West";
        }

        if (direction == new Vector2Int(-1, 0))
        {
            return "NorthWest";
        }

        throw new ArgumentOutOfRangeException(nameof(direction), direction, "Not an isometric direction");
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

    private void SetDirection(string direction)
    {
        directionName = direction;
        directionSet = config.terrainPalette.GetEliasDirection(direction);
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
