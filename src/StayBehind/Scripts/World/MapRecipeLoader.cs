using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using StayBehind.Core;

namespace StayBehind.World;

public sealed class MapRecipeValidationException : InvalidOperationException
{
    public MapRecipeValidationException(string message) : base(message) { }
    public MapRecipeValidationException(string message, Exception innerException) : base(message, innerException) { }
}

public sealed class MapRecipeChunkPlacement
{
    public string InstanceId { get; init; } = string.Empty;
    public string ChunkId { get; init; } = string.Empty;
    public Vec3 Origin { get; init; }
    public int RotationDegrees { get; init; }
    public bool IsPrimaryPoi { get; init; }
}

public sealed class MapRecipeSocketConnection
{
    public string FromInstanceId { get; init; } = string.Empty;
    public string FromSocket { get; init; } = string.Empty;
    public string ToInstanceId { get; init; } = string.Empty;
    public string ToSocket { get; init; } = string.Empty;
}

public sealed class MapRecipe
{
    public string SiteId { get; init; } = string.Empty;
    public IReadOnlyList<MapRecipeChunkPlacement> Chunks { get; init; } = Array.Empty<MapRecipeChunkPlacement>();
    public IReadOnlyList<MapRecipeSocketConnection> Connections { get; init; } = Array.Empty<MapRecipeSocketConnection>();
}

/// <summary>
/// Pure C# JSON loader for declarative MapRecipe files.
/// </summary>
public static class MapRecipeLoader
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private sealed class Vec3Json
    {
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }
    }

    private sealed class ChunkPlacementJson
    {
        public string InstanceId { get; set; }
        public string ChunkId { get; set; }
        public Vec3Json Origin { get; set; }
        public int RotationDegrees { get; set; }
        public bool IsPrimaryPoi { get; set; }
    }

    private sealed class SocketConnectionJson
    {
        public string FromInstanceId { get; set; }
        public string From { get; set; }
        public string FromSocket { get; set; }
        public string ToInstanceId { get; set; }
        public string To { get; set; }
        public string ToSocket { get; set; }
    }

    private sealed class RecipeJson
    {
        public string SiteId { get; set; }
        public List<ChunkPlacementJson> Chunks { get; set; }
        public List<SocketConnectionJson> Connections { get; set; }
    }

    public static MapRecipe ParseJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new MapRecipeValidationException("MapRecipe JSON cannot be empty.");
        }

        RecipeJson raw;
        try
        {
            raw = JsonSerializer.Deserialize<RecipeJson>(json, SerializerOptions);
        }
        catch (JsonException ex)
        {
            throw new MapRecipeValidationException($"Invalid MapRecipe JSON: {ex.Message}", ex);
        }

        if (raw == null)
        {
            throw new MapRecipeValidationException("MapRecipe JSON deserialized to null.");
        }

        if (string.IsNullOrWhiteSpace(raw.SiteId))
        {
            throw new MapRecipeValidationException("MapRecipe must specify a non-empty 'siteId'.");
        }

        if (raw.Chunks == null || raw.Chunks.Count == 0)
        {
            throw new MapRecipeValidationException($"MapRecipe '{raw.SiteId}' must define at least one chunk placement.");
        }

        var chunks = new List<MapRecipeChunkPlacement>(raw.Chunks.Count);
        for (int i = 0; i < raw.Chunks.Count; i++)
        {
            ChunkPlacementJson item = raw.Chunks[i];
            if (item == null || string.IsNullOrWhiteSpace(item.ChunkId))
            {
                throw new MapRecipeValidationException($"MapRecipe '{raw.SiteId}' chunk entry #{i} is missing 'chunkId'.");
            }

            string instanceId = string.IsNullOrWhiteSpace(item.InstanceId) ? item.ChunkId : item.InstanceId;
            Vec3 origin = item.Origin == null
                ? new Vec3(0.0f, 0.0f, 0.0f)
                : new Vec3(item.Origin.X, item.Origin.Y, item.Origin.Z);

            chunks.Add(new MapRecipeChunkPlacement
            {
                InstanceId = instanceId,
                ChunkId = item.ChunkId,
                Origin = origin,
                RotationDegrees = item.RotationDegrees,
                IsPrimaryPoi = item.IsPrimaryPoi,
            });
        }

        var connections = new List<MapRecipeSocketConnection>(raw.Connections?.Count ?? 0);
        if (raw.Connections != null)
        {
            for (int i = 0; i < raw.Connections.Count; i++)
            {
                SocketConnectionJson conn = raw.Connections[i];
                if (conn == null)
                {
                    throw new MapRecipeValidationException($"MapRecipe '{raw.SiteId}' connection #{i} cannot be null.");
                }

                string fromInstance = !string.IsNullOrWhiteSpace(conn.FromInstanceId) ? conn.FromInstanceId : conn.From;
                string toInstance = !string.IsNullOrWhiteSpace(conn.ToInstanceId) ? conn.ToInstanceId : conn.To;

                if (string.IsNullOrWhiteSpace(fromInstance)
                    || string.IsNullOrWhiteSpace(conn.FromSocket)
                    || string.IsNullOrWhiteSpace(toInstance)
                    || string.IsNullOrWhiteSpace(conn.ToSocket))
                {
                    throw new MapRecipeValidationException(
                        $"MapRecipe '{raw.SiteId}' connection #{i} must specify fromInstanceId, fromSocket, toInstanceId, and toSocket.");
                }

                connections.Add(new MapRecipeSocketConnection
                {
                    FromInstanceId = fromInstance,
                    FromSocket = conn.FromSocket,
                    ToInstanceId = toInstance,
                    ToSocket = conn.ToSocket,
                });
            }
        }

        return new MapRecipe
        {
            SiteId = raw.SiteId,
            Chunks = chunks,
            Connections = connections,
        };
    }

    public static MapRecipe LoadFromFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new MapRecipeValidationException("MapRecipe file path cannot be empty.");
        }

        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"MapRecipe file not found: {path}", path);
        }

        return ParseJson(File.ReadAllText(path));
    }
}
