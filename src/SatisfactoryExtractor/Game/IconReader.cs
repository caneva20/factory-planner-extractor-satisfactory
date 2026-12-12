using CUE4Parse.Compression;
using CUE4Parse.FileProvider;
using CUE4Parse.UE4.Assets.Exports.Texture;
using CUE4Parse.UE4.Versions;
using CUE4Parse_Conversion.Options;
using CUE4Parse_Conversion.Textures;
using SkiaSharp;

namespace SatisfactoryExtractor.Game;

/// <summary>Reads item and building icons from the game's paks and encodes them as PNG.</summary>
internal sealed class IconReader : IDisposable {
    private const int MaxBytes = 64 * 1024;

    private readonly DefaultFileProvider _provider;

    private IconReader(DefaultFileProvider provider) {
        _provider = provider;
    }

    public static async Task<IconReader> OpenAsync(GameInstall install) {
        var oodle = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "factory-planner-extractor-satisfactory", OodleHelper.OodleFileName);
        Directory.CreateDirectory(Path.GetDirectoryName(oodle)!);
        await OodleHelper.InitializeAsync(oodle);
        var provider = new DefaultFileProvider(install.PaksPath, SearchOption.TopDirectoryOnly, new VersionContainer(EGame.GAME_UE5_6), StringComparer.OrdinalIgnoreCase) {
            MappingsContainer = new FactoryGameUsmap(install.UsmapPath)
        };

        provider.Initialize();
        await provider.MountAsync();
        return new IconReader(provider);
    }

    /// <summary>Loads a texture reference from the game's docs, such as <c>Texture2D /Game/.../Icon.Icon</c>. Returns null when the texture is missing or cannot be decoded.</summary>
    public byte[]? ReadPng(string reference) {
        var path = ToPackagePath(reference);
        if (path is null || !_provider.TryLoadPackageObject<UTexture2D>(path, out var texture)) {
            return null;
        }

        using var decoded = texture.Decode(new ExportOptions())?.ToSkBitmap();
        return decoded is null ? null : Encode(decoded);
    }

    public void Dispose() => _provider.Dispose();

    /// <summary>Maps <c>Texture2D /Game/X/Icon.Icon</c> to <c>FactoryGame/Content/X/Icon</c>, the package path the provider loads.</summary>
    internal static string? ToPackagePath(string reference) {
        var path = reference.Split(' ', 2)[^1].Trim();
        if (!path.StartsWith("/Game/", StringComparison.Ordinal)) {
            return null;
        }

        var dot = path.LastIndexOf('.');
        return "FactoryGame/Content/" + path[6..(dot < 0 ? path.Length : dot)];
    }

    private static byte[] Encode(SKBitmap bitmap) {
        var current = bitmap;
        while (true) {
            using var image = SKImage.FromBitmap(current);
            using var data = image.Encode(SKEncodedImageFormat.Png, 100);
            if (data.Size <= MaxBytes || current.Width <= 32) {
                return data.ToArray();
            }

            var smaller = current.Resize(new SKImageInfo(current.Width / 2, current.Height / 2), SKFilterQuality.High);
            if (!ReferenceEquals(current, bitmap)) {
                current.Dispose();
            }

            current = smaller;
        }
    }
}
