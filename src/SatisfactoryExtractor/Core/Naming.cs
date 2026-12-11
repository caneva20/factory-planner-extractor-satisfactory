using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace SatisfactoryExtractor.Core;

/// <summary>Identifier, version, and hash formats the definition contract requires.</summary>
internal static class Naming {
    private static readonly Regex SlugPattern = new("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant);
    private static readonly Regex VersionPattern = new("^[a-z0-9]+([.-][a-z0-9]+)*$", RegexOptions.CultureInvariant);

    public static bool IsSlug(string value) => SlugPattern.IsMatch(value);

    public static bool IsVersion(string value) => VersionPattern.IsMatch(value);

    /// <summary>Lowercases an identifier and joins its alphanumeric runs with single hyphens.</summary>
    public static string Slug(string identifier) {
        var builder = new StringBuilder(identifier.Length);
        var pendingSeparator = false;

        foreach (var character in identifier) {
            if (character is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9')) {
                if (pendingSeparator && builder.Length > 0) {
                    builder.Append('-');
                }

                builder.Append(char.ToLowerInvariant(character));
                pendingSeparator = false;
            }
            else {
                pendingSeparator = builder.Length > 0;
            }
        }

        return builder.ToString();
    }
}

/// <summary>
/// Maps game identifiers to definition IDs and refuses collisions, because a published ID can never be reused.
/// </summary>
internal sealed class SlugMap {
    private readonly Dictionary<string, string> _byIdentifier = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _bySlug = new(StringComparer.Ordinal);

    public string Add(string identifier) {
        if (_byIdentifier.TryGetValue(identifier, out var existing)) {
            return existing;
        }

        var slug = Naming.Slug(identifier);

        if (slug.Length == 0) {
            throw new InvalidOperationException($"Identifier '{identifier}' has no letters or digits.");
        }

        if (_bySlug.TryGetValue(slug, out var owner)) {
            throw new InvalidOperationException(
                $"Identifiers '{owner}' and '{identifier}' both map to ID '{slug}'. Resolve the collision before publishing."
            );
        }

        _byIdentifier.Add(identifier, slug);
        _bySlug.Add(slug, identifier);

        return slug;
    }

    public string? Find(string identifier) => _byIdentifier.TryGetValue(identifier, out var slug) ? slug : null;

    /// <summary>Returns the game identifier a published ID was built from.</summary>
    public string? Identifier(string slug) => _bySlug.TryGetValue(slug, out var identifier) ? identifier : null;
}
