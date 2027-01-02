using System;
using UnityEngine;

public enum TerrainKind
{
    Ash = 0,
    Grass = 1,
    Rock = 2
}

[Serializable]
public sealed class EliasDirectionSet
{
    public string direction;
    public string idleResource;
    public string[] walkResources = new string[0];
    public bool placeholder;
}

[CreateAssetMenu(menuName = "Sundered Crusade/Terrain Palette")]
public sealed class TerrainPalette : ScriptableObject
{
    public string[] ashTiles = new string[0];
    public string[] grassTiles = new string[0];
    public string[] rockTiles = new string[0];
    public string[] ashGrassTiles = new string[0];
    public string[] grassAshTiles = new string[0];
    public string[] ashRockTiles = new string[0];
    public string[] rockAshTiles = new string[0];
    public string[] grassRockTiles = new string[0];
    public string[] rockGrassTiles = new string[0];
    public string[] decals = new string[0];
    public EliasDirectionSet[] eliasDirections = new EliasDirectionSet[0];

    public string GetBaseResource(TerrainKind kind, int variant)
    {
        switch (kind)
        {
            case TerrainKind.Ash:
                return Select(ashTiles, variant, "ash");
            case TerrainKind.Grass:
                return Select(grassTiles, variant, "grass");
            case TerrainKind.Rock:
                return Select(rockTiles, variant, "rock");
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
        }
    }

    public string GetTransitionResource(TerrainKind from, TerrainKind to, int variant)
    {
        string[] resources;
        if (from == TerrainKind.Ash && to == TerrainKind.Grass)
        {
            resources = ashGrassTiles;
        }
        else if (from == TerrainKind.Grass && to == TerrainKind.Ash)
        {
            resources = grassAshTiles;
        }
        else if (from == TerrainKind.Ash && to == TerrainKind.Rock)
        {
            resources = ashRockTiles;
        }
        else if (from == TerrainKind.Rock && to == TerrainKind.Ash)
        {
            resources = rockAshTiles;
        }
        else if (from == TerrainKind.Grass && to == TerrainKind.Rock)
        {
            resources = grassRockTiles;
        }
        else if (from == TerrainKind.Rock && to == TerrainKind.Grass)
        {
            resources = rockGrassTiles;
        }
        else
        {
            return GetBaseResource(from, variant);
        }

        // A missing transition set falls back to the base terrain rather than
        // making a content edit break map generation.
        return resources == null || resources.Length == 0
            ? GetBaseResource(from, variant)
            : Select(resources, variant, $"{from}_{to}_transition");
    }

    public string GetDecalResource(int variant)
    {
        return Select(decals, variant, "decal");
    }

    public EliasDirectionSet GetEliasDirection(int index)
    {
        if (eliasDirections == null || index < 0 || index >= eliasDirections.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(index), $"Missing Elias direction {index}");
        }

        return eliasDirections[index];
    }

    public EliasDirectionSet GetEliasDirection(string direction)
    {
        if (eliasDirections != null)
        {
            foreach (EliasDirectionSet directionSet in eliasDirections)
            {
                if (directionSet != null &&
                    string.Equals(directionSet.direction, direction, StringComparison.Ordinal))
                {
                    return directionSet;
                }
            }
        }

        throw new ArgumentOutOfRangeException(
            nameof(direction), direction, $"Missing Elias direction {direction}");
    }

    private static string Select(string[] resources, int variant, string label)
    {
        if (resources == null || resources.Length == 0)
        {
            throw new InvalidOperationException($"Terrain palette has no {label} resources.");
        }

        return resources[Mathf.Abs(variant) % resources.Length];
    }
}
