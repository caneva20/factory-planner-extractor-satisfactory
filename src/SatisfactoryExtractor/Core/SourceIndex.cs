using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace SatisfactoryExtractor.Core;

internal sealed record IndexEntry(int Revision, string Sha256);

/// <summary>Reads and updates the extractor's merged <c>index.json</c>, replacing only the exported variant.</summary>
internal static class SourceIndex {
    public static IndexEntry? FindEntry(string path, string gameId, string versionId, string variantId) {
        if (!File.Exists(path)) {
            return null;
        }

        var definition = FindVariant(Read(path), gameId, versionId, variantId)?["definition"] as JsonObject;

        return definition?["revision"] is double revision && definition["sha256"] is string sha256
            ? new IndexEntry((int) revision, sha256)
            : null;
    }

    public static byte[] Merge(
        string path,
        string sourceId,
        string sourceName,
        (string Id, string Name) game,
        (string Id, string Name) version,
        (string Id, string Name) variant,
        string definitionUrl,
        IndexEntry entry
    ) {
        var root = File.Exists(path)
            ? Read(path)
            : new JsonObject { ["schemaVersion"] = 1, ["id"] = sourceId, ["name"] = sourceName };

        if (root["id"] as string != sourceId) {
            throw new InvalidDataException($"'{path}' belongs to source '{root["id"]}', not '{sourceId}'.");
        }

        root["extractor"] = new JsonObject { ["version"] = ExtractorInfo.Version };

        var variantNode = FindVariant(root, game.Id, version.Id, variant.Id)
            ?? AddVariant(root, game, version, variant);

        Rename(root, "games", game);
        Rename(Child(root, "games", game.Id)!, "versions", version);
        variantNode["name"] = variant.Name;

        variantNode["definition"] = new JsonObject {
            ["url"] = definitionUrl,
            ["revision"] = entry.Revision,
            ["sha256"] = entry.Sha256
        };

        return Json.ToBytes(root);
    }

    private static void Rename(JsonObject parent, string key, (string Id, string Name) child) {
        if (Child(parent, key, child.Id) is { } node) {
            node["name"] = child.Name;
        }
    }

    private static JsonObject Read(string path) =>
        Json.Parse(File.ReadAllText(path)) as JsonObject
        ?? throw new InvalidDataException($"'{path}' is not a JSON object.");

    private static JsonObject? FindVariant(JsonObject root, string gameId, string versionId, string variantId) =>
        Child(root, "games", gameId) is { } game && Child(game, "versions", versionId) is { } version
            ? Child(version, "variants", variantId)
            : null;

    private static JsonObject? Child(JsonObject parent, string key, string id) =>
        parent[key] is List<object?> list
            ? list.OfType<JsonObject>().FirstOrDefault(node => node["id"] as string == id)
            : null;

    private static JsonObject AddVariant(
        JsonObject root,
        (string Id, string Name) game,
        (string Id, string Name) version,
        (string Id, string Name) variant
    ) {
        var gameNode = Child(root, "games", game.Id) ?? Append(root, "games", game);
        var versionNode = Child(gameNode, "versions", version.Id) ?? Append(gameNode, "versions", version);

        return Child(versionNode, "variants", variant.Id) ?? Append(versionNode, "variants", variant);
    }

    private static JsonObject Append(JsonObject parent, string key, (string Id, string Name) child) {
        var list = parent[key] as List<object?> ?? new List<object?>();
        parent[key] = list;
        var node = new JsonObject { ["id"] = child.Id, ["name"] = child.Name };
        list.Add(node);

        return node;
    }
}
