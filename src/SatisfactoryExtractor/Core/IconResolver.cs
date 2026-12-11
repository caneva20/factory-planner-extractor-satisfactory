using System;
using System.Collections.Generic;

namespace SatisfactoryExtractor.Core;

internal sealed record IconFile(string Path, byte[] Bytes);

/// <summary>
/// Turns a game icon identifier into a PNG file below the variant's icon folder and returns its path relative to
/// the definition. An icon the renderer cannot produce is left out, and the app shows its generic icon.
/// </summary>
internal sealed class IconResolver(string iconRoot, Func<string, byte[]?> render) {
    private readonly List<IconFile> _files = new();

    public IReadOnlyList<IconFile> Files => _files;

    public string? ForItem(string id, string? iconIdentifier) => Resolve("items", id, iconIdentifier);

    public string? ForMachine(string id, string? iconIdentifier) => Resolve("machines", id, iconIdentifier);

    public string? ForRecipe(string id, string? iconIdentifier) => Resolve("recipes", id, iconIdentifier);

    private string? Resolve(string folder, string id, string? iconIdentifier) {
        if (iconIdentifier is null || render(iconIdentifier) is not { } png) {
            return null;
        }

        var path = $"{iconRoot}/{folder}/{id}.png";
        _files.Add(new IconFile(path, png));

        return path;
    }
}
