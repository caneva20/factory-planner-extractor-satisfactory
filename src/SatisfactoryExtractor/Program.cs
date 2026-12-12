using SatisfactoryExtractor.Core;
using SatisfactoryExtractor.Game;

const string GameId = "satisfactory";
const string SourceId = "factory-planner-extractor-satisfactory";

var gamePath = Option("--game");
var output = Option("--out") ?? DropFolder.Resolve(Environment.GetEnvironmentVariable, OperatingSystem.IsWindows());
var variant = Option("--variant") ?? "Vanilla";
var force = args.Contains("--force");

var install = gamePath is null ? GameInstall.Find() : GameInstall.Open(gamePath);
if (install is null) {
    Console.Error.WriteLine("Satisfactory was not found. Pass the install folder with --game <path>.");
    return 1;
}

var version = install.Version;
var stamp = ExportGate.Stamp([ExtractorInfo.Version, install.BuildId ?? "", version]);
Console.WriteLine($"Game: {install.Root} (version {version}, build {install.BuildId ?? "unknown"})");

if (!force && ExportGate.IsCurrent(output, SourceId, GameId, version, variant, stamp)) {
    Console.WriteLine("Already exported. Pass --force to export again.");
    return 0;
}

var data = DocsReader.Read(install.DocsPath, version);
using var icons = await IconReader.OpenAsync(install);
var result = Exporter.Export(new ExportRequest(
    output,
    SourceId,
    "Satisfactory Extractor",
    GameId,
    "Satisfactory",
    version,
    variant,
    "minute",
    stamp,
    data,
    icons.ReadPng
));

var definition = result.Build.Definition;
Console.WriteLine($"{(result.Changed ? "Exported" : "Unchanged")}: revision {result.Revision}, {definition.Items.Count} items, {definition.Machines.Count} machines, {definition.Recipes.Count} recipes, {result.Build.Icons.Count} icons.");
Console.WriteLine(result.DefinitionPath);

foreach (var skipped in result.Build.Skipped) {
    Console.WriteLine($"Skipped {skipped.Identifier}: {skipped.Reason}");
}

return 0;

string? Option(string name) => args.SkipWhile(argument => argument != name).Skip(1).FirstOrDefault();
