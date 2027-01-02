using UnityEngine;

[CreateAssetMenu(menuName = "Sundered Crusade/Milestone 1 Config")]
public sealed class Milestone1Config : ScriptableObject
{
    [Header("Map")]
    [Min(3)] public int mapSize = 20;
    public int seed = 1348;
    [Range(0.01f, 1f)] public float noiseScale = 0.14f;
    [Range(0f, 1f)] public float noiseDetailMix = 0.18f;
    [Range(0f, 1f)] public float grassThreshold = 0.52f;
    [Range(0f, 1f)] public float rockThreshold = 0.68f;
    [Min(8)] public int tileWidth = 64;
    [Min(8)] public int tileHeight = 32;

    [Header("Node placement")]
    [Min(1)] public int placementAttempts = 5000;
    [Min(0f)] public float nodeMinDistance = 1.6f;
    [Min(0f)] public float spawnClearRadius = 2.5f;
    public Vector2 playerSpawn = new Vector2(9.5f, 9.5f);

    [Header("Player")]
    [Min(0.1f)] public float playerMoveSpeed = 90f;
    [Min(0.01f)] public float playerCollisionRadius = 0.25f;
    [Min(0.01f)] public float playerMapMargin = 0.35f;
    [Min(0.1f)] public float playerAnimationFramesPerSecond = 8f;

    [Header("Presentation")]
    [Min(1f)] public float cameraOrthographicSize = 360f;
    [Range(0f, 1f)] public float decalChance = 0.22f;

    [Header("Logging")]
    public bool verboseLogging = true;

    [Header("Data assets")]
    public TerrainPalette terrainPalette;
    public NodeDefinition[] nodeDefinitions = new NodeDefinition[0];
}
