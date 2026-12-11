using SatisfactoryExtractor.Game;

var gamePath = args.SkipWhile(argument => argument != "--game").Skip(1).FirstOrDefault();
var install = gamePath is null ? GameInstall.Find() : GameInstall.Open(gamePath);
if (install is null) {
    Console.Error.WriteLine("Satisfactory was not found. Pass the install folder with --game <path>.");
    return 1;
}

Console.WriteLine($"Game: {install.Root} (build {install.BuildId ?? "unknown"})");
using var icons = await IconReader.OpenAsync(install);
var probe = icons.ReadPng("Texture2D /Game/FactoryGame/Resource/Parts/IronPlate/UI/IconDesc_IronPlates_256.IconDesc_IronPlates_256");
Console.WriteLine(probe is null ? "Icon probe failed." : $"Icon probe: {probe.Length} bytes");
return probe is null ? 1 : 0;
