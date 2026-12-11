using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace SatisfactoryExtractor.Core;

internal sealed record ExportRequest(
    string OutputRoot,
    string SourceId,
    string SourceName,
    string GameId,
    string GameName,
    string VersionName,
    string VariantName,
    string RateUnit,
    string Stamp,
    GameData Data,
    Func<string, byte[]?> RenderIcon
);

internal sealed record ExportResult(
    string SourceFolder,
    string DefinitionPath,
    int Revision,
    string Sha256,
    bool Changed,
    BuildResult Build
);

/// <summary>
/// Builds the definition and writes it into the extractor's source folder. Definition and icons come first and
/// <c>index.json</c> last, so a load that starts mid-export fails its hash check and keeps the previous version.
/// </summary>
internal static class Exporter {
    public static ExportResult Export(ExportRequest request) {
        var variantId = Naming.Slug(request.VariantName);

        if (variantId.Length == 0) {
            throw new InvalidDataException("The variant name has no letters or digits.");
        }

        var data = request.Data;
        var sourceFolder = Path.Combine(request.OutputRoot, request.SourceId);
        var indexPath = Path.Combine(sourceFolder, "index.json");
        var existing = SourceIndex.FindEntry(indexPath, request.GameId, data.Version, variantId);
        var renderCache = new Dictionary<string, byte[]?>(StringComparer.Ordinal);

        BuildResult Build(int revision) => DefinitionBuilder.Build(
            data,
            new BuildOptions(request.GameId, variantId, revision, request.RateUnit),
            new IconResolver($"icons/{variantId}", identifier => {
                if (!renderCache.TryGetValue(identifier, out var png)) {
                    renderCache[identifier] = png = request.RenderIcon(identifier);
                }

                return png;
            })
        );

        var revision = existing?.Revision ?? 1;
        var built = Build(revision);
        var bytes = DefinitionJson.Serialize(built.Definition);
        var sha256 = Hash(bytes);
        var changed = existing is null || existing.Sha256 != sha256;

        if (existing is not null && changed) {
            revision = existing.Revision + 1;
            built = Build(revision);
            bytes = DefinitionJson.Serialize(built.Definition);
            sha256 = Hash(bytes);
        }

        DefinitionValidator.Validate(built.Definition, built.Icons);

        var versionFolder = Path.Combine(sourceFolder, request.GameId, data.Version);
        var definitionPath = Path.Combine(versionFolder, $"{variantId}.json");

        foreach (var icon in built.Icons) {
            AtomicFile.Write(Path.Combine(versionFolder, icon.Path.Replace('/', Path.DirectorySeparatorChar)), icon.Bytes);
        }

        AtomicFile.Write(definitionPath, bytes);
        AtomicFile.Write(
            indexPath,
            SourceIndex.Merge(
                indexPath,
                request.SourceId,
                request.SourceName,
                (request.GameId, request.GameName),
                (data.Version, request.VersionName),
                (variantId, request.VariantName.Trim()),
                $"{request.GameId}/{data.Version}/{variantId}.json",
                new IndexEntry(revision, sha256)
            )
        );

        ExportGate.Record(sourceFolder, data.Version, variantId, request.Stamp);
        RemoveStaleIcons(Path.Combine(versionFolder, "icons", variantId), built.Icons, versionFolder);

        return new ExportResult(sourceFolder, definitionPath, revision, sha256, changed, built);
    }

    private static void RemoveStaleIcons(string iconFolder, IReadOnlyList<IconFile> written, string versionFolder) {
        if (!Directory.Exists(iconFolder)) {
            return;
        }

        var keep = new HashSet<string>(
            written.Select(icon => Path.GetFullPath(Path.Combine(versionFolder, icon.Path.Replace('/', Path.DirectorySeparatorChar)))),
            StringComparer.Ordinal
        );

        foreach (var file in Directory.EnumerateFiles(iconFolder, "*.png", SearchOption.AllDirectories)) {
            if (!keep.Contains(Path.GetFullPath(file))) {
                File.Delete(file);
            }
        }
    }

    private static string Hash(byte[] bytes) {
        using var sha = SHA256.Create();
        var builder = new StringBuilder(64);

        foreach (var value in sha.ComputeHash(bytes)) {
            builder.Append(value.ToString("x2"));
        }

        return builder.ToString();
    }
}
