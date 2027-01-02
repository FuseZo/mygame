using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Loads supplied PNGs as point-filtered sprites without import smoothing.</summary>
public static class ArtLibrary
{
    private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

    public static Sprite Get(string resourcePath)
    {
        if (string.IsNullOrWhiteSpace(resourcePath))
        {
            throw new InvalidOperationException("A sprite resource path is empty.");
        }

        if (Cache.TryGetValue(resourcePath, out Sprite cached))
        {
            return cached;
        }

        Texture2D texture = Resources.Load<Texture2D>(resourcePath);
        if (texture == null)
        {
            throw new InvalidOperationException($"Missing sprite texture: Resources/{resourcePath}");
        }

        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;
        Sprite sprite = Sprite.Create(
            texture,
            new Rect(0, 0, texture.width, texture.height),
            new Vector2(0.5f, 0.5f),
            1f);
        sprite.name = resourcePath;
        Cache.Add(resourcePath, sprite);
        return sprite;
    }
}
