using System.Text.Json;
using System.Text.RegularExpressions;

namespace SatisfactoryExtractor.Game;

/// <summary>A Satisfactory installation and the files the extractor reads from it.</summary>
internal sealed partial class GameInstall {
    private const string SteamAppId = "526870";

    private GameInstall(string root) {
        Root = root;
    }

    public string Root { get; }

    public string DocsPath => Path.Combine(Root, "CommunityResources", "Docs", "en-US.json");

    public string UsmapPath => Path.Combine(Root, "CommunityResources", "FactoryGame.usmap");

    public string PaksPath => Path.Combine(Root, "FactoryGame", "Content", "Paks");

    public string VersionPath => Path.Combine(Root, "Engine", "Binaries", "Win64", "FactoryGameSteam-Win64-Shipping.version");

    /// <summary>The game version, such as 1.2.5.2, from the build's version file.</summary>
    public string Version => ReadVersion(VersionPath);

    /// <summary>The Steam build id, which changes with every game update. Null when the install has no Steam manifest.</summary>
    public string? BuildId { get; init; }

    public static GameInstall Open(string root) {
        var install = new GameInstall(root) { BuildId = ReadBuildId(root) };
        foreach (var path in new[] { install.DocsPath, install.UsmapPath, install.PaksPath, install.VersionPath }) {
            if (!File.Exists(path) && !Directory.Exists(path)) {
                throw new FileNotFoundException($"Not a Satisfactory install, missing {path}");
            }
        }

        return install;
    }

    public static GameInstall? Find() {
        foreach (var library in SteamLibraries()) {
            var root = Path.Combine(library, "steamapps", "common", "Satisfactory");
            if (File.Exists(Path.Combine(library, "steamapps", $"appmanifest_{SteamAppId}.acf")) && Directory.Exists(root)) {
                return Open(root);
            }
        }

        return null;
    }

    private static IEnumerable<string> SteamLibraries() {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var steamRoots = new[] {
            Path.Combine(home, ".local", "share", "Steam"),
            Path.Combine(home, ".steam", "steam"),
            Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", ".local", "share", "Steam"),
            @"C:\Program Files (x86)\Steam",
            @"C:\Program Files\Steam"
        };

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var steam in steamRoots.Where(Directory.Exists)) {
            if (seen.Add(steam)) {
                yield return steam;
            }

            var libraries = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(libraries)) {
                continue;
            }

            foreach (Match match in LibraryPath().Matches(File.ReadAllText(libraries))) {
                var path = match.Groups[1].Value.Replace(@"\\", @"\");
                if (seen.Add(path)) {
                    yield return path;
                }
            }
        }
    }

    private static string ReadVersion(string path) {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.GetProperty("GameVersion").GetString()!;
    }

    private static string? ReadBuildId(string root) {
        var manifest = Path.Combine(Path.GetFullPath(Path.Combine(root, "..", "..")), $"appmanifest_{SteamAppId}.acf");
        return File.Exists(manifest) ? BuildIdValue().Match(File.ReadAllText(manifest)) is { Success: true } match ? match.Groups[1].Value : null : null;
    }

    [GeneratedRegex("\"path\"\\s+\"([^\"]+)\"")]
    private static partial Regex LibraryPath();

    [GeneratedRegex("\"buildid\"\\s+\"(\\d+)\"")]
    private static partial Regex BuildIdValue();
}
