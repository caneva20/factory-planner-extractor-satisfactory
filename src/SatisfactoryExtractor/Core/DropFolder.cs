using System;
using System.IO;

namespace SatisfactoryExtractor.Core;

/// <summary>
/// Finds Factory Planner's local-sources folder. Under Wine or Proton the game sees a Windows file system, so the
/// Linux folder is reached through the <c>Z:</c> drive, which maps to the Linux root.
/// </summary>
internal static class DropFolder {
    public static bool IsWine(Func<string, string?> environment) =>
        !string.IsNullOrEmpty(environment("WINEPREFIX")) || !string.IsNullOrEmpty(environment("STEAM_COMPAT_DATA_PATH"));

    public static string Resolve(Func<string, string?> environment) {
        if (!IsWine(environment)) {
            var appData = environment("APPDATA");

            if (string.IsNullOrEmpty(appData)) {
                throw new InvalidOperationException("APPDATA is not set. Set the output folder in the mod settings.");
            }

            return Path.Combine(appData, "FactoryPlanner", "local-sources");
        }

        var config = environment("XDG_CONFIG_HOME");

        if (string.IsNullOrEmpty(config)) {
            var home = environment("HOME");

            if (string.IsNullOrEmpty(home)) {
                throw new InvalidOperationException("HOME is not set. Set the output folder in the mod settings.");
            }

            config = home!.TrimEnd('/') + "/.config";
        }

        return "Z:" + config + "/FactoryPlanner/local-sources";
    }
}
