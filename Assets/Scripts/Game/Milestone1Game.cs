using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Composition root for Milestone 1 steps 1-3 only.</summary>
public sealed class Milestone1Game : MonoBehaviour
{
    [SerializeField] private Milestone1Config config;
    private GameObject worldRoot;
    private PlayerMovement player;
    private WorldCollision collision;
    private TerrainCell[] cells = new TerrainCell[0];
    private List<NodePlacement> placements = new List<NodePlacement>();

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
            placements = placer.Generate();
            foreach (NodePlacement placement in placements)
            {
                var nodeObject = new GameObject("Node");
                nodeObject.transform.SetParent(worldRoot.transform, false);
                nodeObject.AddComponent<WorldNode>().Initialize(placement, config);
            }

            var playerObject = new GameObject("Player");
            playerObject.transform.SetParent(worldRoot.transform, false);
            player = playerObject.AddComponent<PlayerMovement>();
            player.Initialize(config, collision);
            EnsureCamera();
            GameLogger.Info($"World built: {cells.Length} cells, {placements.Count} nodes");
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

        camera.orthographic = true;
        camera.orthographicSize = config.cameraOrthographicSize;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.055f, 0.06f, 0.07f, 1f);
        float center = (config.mapSize - 1) * 0.5f;
        Vector2 worldCenter = IsoMath.GridToWorld(
            new Vector2(center, center), config.tileWidth, config.tileHeight);
        camera.transform.position = new Vector3(worldCenter.x, worldCenter.y, -1000f);
        camera.transform.rotation = Quaternion.identity;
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

            for (int i = 0; i < collision.Nodes.Count; i++)
            {
                NodePlacement node = collision.Nodes[i];
                if (node.Cell.x < 0 || node.Cell.y < 0 ||
                    node.Cell.x >= config.mapSize || node.Cell.y >= config.mapSize)
                {
                    errors++;
                    GameLogger.Error($"Self-test: node outside map: {node.Cell}");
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
                        GameLogger.Error($"Self-test: nodes too close: {node.Cell} and {other.Cell}");
                    }
                }
            }
        }

        GameLogger.Info($"SELF-TEST {(errors == 0 ? "PASS" : "FAIL")}: {errors} error(s), {placements.Count} nodes");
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
        const float height = 174f;
        GUI.Box(new Rect(12f, 12f, width, height), GUIContent.none);
        string playerStatus = player == null
            ? "Building world..."
            : $"Player grid: {player.GridPosition:F2} | Facing: {player.CurrentDirection}";
        GUI.Label(
            new Rect(24f, 20f, width - 24f, height - 16f),
            $"THE SUNDERED CRUSADE | Milestone 1 steps 1-3\n" +
            $"Seed: {config.seed} | Map: {config.mapSize}x{config.mapSize} | Nodes: {placements.Count}\n" +
            "W/Up=Up  D/Right=Right  S/Down=Down  A/Left=Left\n" +
            "Hold pairs for diagonals; A+D and W+S cancel\n" +
            "R=regenerate  F1=verbose logs  F2=self-test\n" +
            playerStatus);
    }
}
