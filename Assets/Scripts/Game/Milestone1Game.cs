using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Composition root for the playable Milestone 1 world.</summary>
public sealed class Milestone1Game : MonoBehaviour
{
    [SerializeField] private Milestone1Config config;
    private GameObject worldRoot;
    private PlayerMovement player;
    private WorldCollision collision;
    private Camera worldCamera;
    private TerrainCell[] cells = new TerrainCell[0];
    private List<NodePlacement> placements = new List<NodePlacement>();
    private int regularNodeCount;
    private int altarCount;

    private static readonly KeyCode[] TrackedKeys =
    {
        KeyCode.W, KeyCode.A, KeyCode.S, KeyCode.D,
        KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow,
        KeyCode.R, KeyCode.F1, KeyCode.F2
    };

    private void Start()
    {
        if (config == null)
        {
            config = Resources.Load<Milestone1Config>("Config/Milestone1Config");
        }

        if (config == null)
        {
            GameLogger.Error("Milestone1Config is missing.");
            return;
        }

        GameLogger.Verbose = config.verboseLogging;
        EnsureCamera();
        BuildWorld();
    }

    private void Update()
    {
        LogInput();
        if (config == null)
        {
            return;
        }

        if (Input.GetKeyDown(KeyCode.R))
        {
            GameLogger.Info("Action: regenerate world");
            BuildWorld();
        }

        if (Input.GetKeyDown(KeyCode.F1))
        {
            config.verboseLogging = !config.verboseLogging;
            GameLogger.Verbose = config.verboseLogging;
            GameLogger.Info($"Verbose logging: {config.verboseLogging}");
        }

        if (Input.GetKeyDown(KeyCode.F2))
        {
            RunDiagnostics();
        }
    }

    private void LateUpdate()
    {
        FollowPlayerCamera();
    }

    public void BuildWorld()
    {
        if (config == null)
        {
            return;
        }

        if (worldRoot != null)
        {
            worldRoot.SetActive(false);
            Destroy(worldRoot);
        }

        player = null;
        placements = new List<NodePlacement>();
        regularNodeCount = 0;
        altarCount = 0;
        cells = new TerrainCell[0];
        worldRoot = new GameObject("Milestone1World");
        collision = new WorldCollision(config);

        try
        {
            var generator = new MapGenerator(config);
            cells = generator.Generate();
            var mapObject = new GameObject("Map");
            mapObject.transform.SetParent(worldRoot.transform, false);
            var mapRenderer = mapObject.AddComponent<MapRenderer>();
            mapRenderer.Initialize(config, cells);

            var placer = new NodePlacer(config, collision);
            placements = placer.Generate(cells);
            foreach (NodePlacement placement in placements)
            {
                if (placement.Definition.kind == NodeKind.Altar)
                {
                    altarCount++;
                }
                else
                {
                    regularNodeCount++;
                }

                var nodeObject = new GameObject("Node");
                nodeObject.transform.SetParent(worldRoot.transform, false);
                nodeObject.AddComponent<WorldNode>().Initialize(placement, config);
            }

            var playerObject = new GameObject("Player");
            playerObject.transform.SetParent(worldRoot.transform, false);
            player = playerObject.AddComponent<PlayerMovement>();
            player.Initialize(config, collision);
            EnsureCamera();
            FollowPlayerCamera();
            GameLogger.Info(
                $"World built: {cells.Length} cells, {regularNodeCount} nodes, {altarCount} altar");
        }
        catch (Exception exception)
        {
            GameLogger.Error($"World build failed: {exception}");
        }
    }

    private void EnsureCamera()
    {
        Camera camera = Camera.main;
        if (camera == null)
        {
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            camera = cameraObject.AddComponent<Camera>();
        }

        worldCamera = camera;
        camera.orthographic = true;
        camera.orthographicSize = config.cameraOrthographicSize;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.055f, 0.06f, 0.07f, 1f);
        camera.transform.rotation = Quaternion.identity;

        Vector2 initialPosition = player != null
            ? new Vector2(player.transform.position.x, player.transform.position.y)
            : IsoMath.GridToWorld(config.playerSpawn, config.tileWidth, config.tileHeight);
        camera.transform.position = new Vector3(initialPosition.x, initialPosition.y, -1000f);
    }

    private void FollowPlayerCamera()
    {
        if (player == null || worldCamera == null)
        {
            return;
        }

        Vector3 position = worldCamera.transform.position;
        position.x = player.transform.position.x;
        position.y = player.transform.position.y;
        worldCamera.transform.position = position;
    }

    private static void LogInput()
    {
        foreach (KeyCode key in TrackedKeys)
        {
            if (Input.GetKeyDown(key))
            {
                GameLogger.Info($"Input down: {key}");
            }
            else if (Input.GetKeyUp(key))
            {
                GameLogger.Info($"Input up: {key}");
            }
        }
    }

    private void RunDiagnostics()
    {
        FollowPlayerCamera();
        int errors = 0;
        if (cells.Length != config.mapSize * config.mapSize)
        {
            errors++;
            GameLogger.Error($"Self-test: expected {config.mapSize * config.mapSize} cells, found {cells.Length}");
        }

        if (!ValidatePlayerDirections())
        {
            errors++;
        }

        if (collision == null || player == null)
        {
            errors++;
            GameLogger.Error("Self-test: collision or player was not initialized");
        }
        else
        {
            if (!collision.CanStandAt(config.playerSpawn, config.playerCollisionRadius))
            {
                errors++;
                GameLogger.Error("Self-test: player spawn is blocked");
            }

            errors += ValidatePlacementCounts();
            for (int i = 0; i < collision.Nodes.Count; i++)
            {
                NodePlacement node = collision.Nodes[i];
                if (node.Cell.x < 0 || node.Cell.y < 0 ||
                    node.Cell.x >= config.mapSize || node.Cell.y >= config.mapSize)
                {
                    errors++;
                    GameLogger.Error($"Self-test: node outside map: {node.Cell}");
                }

                if (!collision.IsCellOccupied(node.Cell))
                {
                    errors++;
                    GameLogger.Error($"Self-test: object is not registered for collision: {node.Cell}");
                }

                for (int j = i + 1; j < collision.Nodes.Count; j++)
                {
                    NodePlacement other = collision.Nodes[j];
                    float required = Mathf.Max(
                        config.nodeMinDistance,
                        Mathf.Max(node.Definition.minDistance, other.Definition.minDistance));
                    float distance = Vector2.Distance(
                        new Vector2(node.Cell.x, node.Cell.y),
                        new Vector2(other.Cell.x, other.Cell.y));
                    if (distance < required)
                    {
                        errors++;
                        GameLogger.Error($"Self-test: objects too close: {node.Cell} and {other.Cell}");
                    }
                }
            }
        }

        if (worldCamera == null || player == null)
        {
            errors++;
            GameLogger.Error("Self-test: follow camera or player was not initialized");
        }
        else
        {
            float cameraX = Mathf.Abs(worldCamera.transform.position.x - player.transform.position.x);
            float cameraY = Mathf.Abs(worldCamera.transform.position.y - player.transform.position.y);
            if (cameraX > 0.01f || cameraY > 0.01f)
            {
                errors++;
                GameLogger.Error("Self-test: camera is not following the player");
            }
        }

        GameLogger.Info(
            $"SELF-TEST {(errors == 0 ? "PASS" : "FAIL")}: {errors} error(s), " +
            $"{regularNodeCount} nodes, {altarCount} altar");
    }

    private int ValidatePlacementCounts()
    {
        int errors = 0;
        var expected = new int[4];
        if (config.nodeDefinitions != null)
        {
            foreach (NodeDefinition definition in config.nodeDefinitions)
            {
                if (definition != null && (int)definition.kind >= 0 && (int)definition.kind < expected.Length)
                {
                    expected[(int)definition.kind] = definition.spawnCount;
                }
            }
        }

        var actual = new int[4];
        foreach (NodePlacement placement in placements)
        {
            int kind = (int)placement.Definition.kind;
            if (kind >= 0 && kind < actual.Length)
            {
                actual[kind]++;
            }
        }

        for (int kind = 0; kind < expected.Length; kind++)
        {
            if (actual[kind] != expected[kind])
            {
                errors++;
                GameLogger.Error(
                    $"Self-test: {(NodeKind)kind} count expected {expected[kind]}, found {actual[kind]}");
            }
        }

        if (actual[(int)NodeKind.Altar] != 1)
        {
            errors++;
            GameLogger.Error("Self-test: expected exactly one visual altar landmark");
        }

        return errors;
    }

    private static bool ValidatePlayerDirections()
    {
        // Each row is up, right, down, left. Keep this table beside the
        // screen-direction contract so a future input edit cannot silently
        // turn a diagonal into a cardinal movement.
        bool[][] inputs =
        {
            new[] { true, false, false, false },  // W: North
            new[] { true, true, false, false },   // W+D: NorthEast
            new[] { false, true, false, false },  // D: East
            new[] { false, true, true, false },   // S+D: SouthEast
            new[] { false, false, true, false },  // S: South
            new[] { false, false, true, true },   // S+A: SouthWest
            new[] { false, false, false, true },  // A: West
            new[] { true, false, false, true },   // W+A: NorthWest
        };
        Vector2Int[] expected =
        {
            new Vector2Int(-1, -1),
            new Vector2Int(0, -1),
            new Vector2Int(1, -1),
            new Vector2Int(1, 0),
            new Vector2Int(1, 1),
            new Vector2Int(0, 1),
            new Vector2Int(-1, 1),
            new Vector2Int(-1, 0),
        };
        string[] names =
        {
            "North", "NorthEast", "East", "SouthEast",
            "South", "SouthWest", "West", "NorthWest",
        };

        for (int index = 0; index < inputs.Length; index++)
        {
            bool[] input = inputs[index];
            Vector2Int actual = PlayerMovement.DirectionFromScreen(
                input[0], input[1], input[2], input[3]);
            if (actual != expected[index] ||
                PlayerMovement.DirectionName(expected[index]) != names[index])
            {
                GameLogger.Error(
                    $"Self-test: direction case {index} expected {expected[index]}/{names[index]}, found {actual}");
                return false;
            }
        }

        if (PlayerMovement.DirectionFromScreen(true, false, true, false) != Vector2Int.zero ||
            PlayerMovement.DirectionFromScreen(false, true, false, true) != Vector2Int.zero ||
            PlayerMovement.DirectionFromScreen(true, true, true, true) != Vector2Int.zero)
        {
            GameLogger.Error("Self-test: opposite direction keys must cancel");
            return false;
        }

        return true;
    }

    private void OnGUI()
    {
        if (config == null)
        {
            return;
        }

        const float width = 560f;
        const float height = 194f;
        GUI.Box(new Rect(12f, 12f, width, height), GUIContent.none);
        string playerStatus = player == null
            ? "Building world..."
            : $"Player grid: {player.GridPosition:F2} | Facing: {player.CurrentDirection}";
        GUI.Label(
            new Rect(24f, 20f, width - 24f, height - 16f),
            $"THE SUNDERED CRUSADE | Perlin + WFC\n" +
            $"Seed: {config.seed} | Map: {config.mapSize}x{config.mapSize} | " +
            $"Nodes: {regularNodeCount} | Altar: {altarCount}\n" +
            "W/Up=Up  D/Right=Right  S/Down=Down  A/Left=Left\n" +
            "Hold pairs for diagonals; A+D and W+S cancel\n" +
            "R=regenerate  F1=verbose logs  F2=self-test\n" +
            playerStatus);
    }
}
