using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace SatisfactoryExtractor.Core;

/// <summary>
/// Decides whether an export is needed. A stamp summarizes everything that shapes the output; the last exported
/// stamp is kept next to the source's <c>index.json</c>, outside the contract.
/// </summary>
internal static class ExportGate {
    private const string FileName = "export-state.json";

    public static string Stamp(IEnumerable<string> parts) {
        using var sha = SHA256.Create();
        var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(string.Join("\n", parts)));

        return string.Concat(hash.Select(value => value.ToString("x2")));
    }

    public static bool IsCurrent(
        string outputRoot, string sourceId, string gameId, string version, string variantName, string stamp
    ) {
        var variantId = Naming.Slug(variantName);
        var folder = Path.Combine(outputRoot, sourceId);

        return Read(folder).TryGetValue(Key(version, variantId), out var saved)
            && saved == stamp
            && File.Exists(Path.Combine(folder, gameId, version, $"{variantId}.json"))
            && SourceIndex.FindEntry(Path.Combine(folder, "index.json"), gameId, version, variantId) is not null;
    }

    public static void Record(string sourceFolder, string version, string variantId, string stamp) {
        var stamps = Read(sourceFolder);
        stamps[Key(version, variantId)] = stamp;

        var node = new JsonObject();

        foreach (var entry in stamps.OrderBy(pair => pair.Key, StringComparer.Ordinal)) {
            node[entry.Key] = entry.Value;
        }

        AtomicFile.Write(Path.Combine(sourceFolder, FileName), Json.ToBytes(new JsonObject { ["stamps"] = node }));
    }

    private static string Key(string version, string variantId) => $"{version}/{variantId}";

    private static Dictionary<string, string> Read(string sourceFolder) {
        var stamps = new Dictionary<string, string>();
        var path = Path.Combine(sourceFolder, FileName);

        try {
            if (File.Exists(path) && (Json.Parse(File.ReadAllText(path)) as JsonObject)?["stamps"] is JsonObject node) {
                foreach (var member in node.Members) {
                    if (member.Value is string value) {
                        stamps[member.Key] = value;
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException) {
            // An unreadable state only means the next launch exports again.
        }

        return stamps;
    }
}
