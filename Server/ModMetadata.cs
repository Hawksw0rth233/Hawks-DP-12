using SPTarkov.Server.Core.Models.Spt.Mod;
namespace Hawks.DP12;

public record ModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "team.aminus.dp12";
    public string Name { get; init; } = "Hawks's DP-12";
    public string Author { get; init; } = "Hawks";
    public List<string>? Contributors { get; init; }
    public SemanticVersioning.Version Version { get; init; } = new("0.1.1");
    public SemanticVersioning.Range SptVersion { get; init; } = new("~4.1.6");
    public List<string>? Incompatibilities { get; init; }
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; }
    public string? Url { get; init; } = "https://github.com/Hawksw0rth233/Hawks-DP-12";
    public string License { get; init; } = "All rights reserved. Third-party assets belong to their respective owners.";
    public bool HasPrepatcher { get; init; } = false;
}
