namespace SatisfactoryExtractor.Core;

/// <summary>Finds Factory Planner's local-sources folder: <c>%APPDATA%\FactoryPlanner</c> on Windows, the XDG config folder elsewhere.</summary>
internal static class DropFolder {
    public static string Resolve(Func<string, string?> environment, bool windows) {
        if (windows) {
            var appData = environment("APPDATA");

            if (string.IsNullOrEmpty(appData)) {
                throw new InvalidOperationException("APPDATA is not set. Pass the output folder with --out.");
            }

            return Path.Combine(appData, "FactoryPlanner", "local-sources");
        }

        var config = environment("XDG_CONFIG_HOME");

        if (string.IsNullOrEmpty(config)) {
            var home = environment("HOME");

            if (string.IsNullOrEmpty(home)) {
                throw new InvalidOperationException("HOME is not set. Pass the output folder with --out.");
            }

            config = Path.Combine(home, ".config");
        }

        return Path.Combine(config, "FactoryPlanner", "local-sources");
    }
}
