using SPTarkov.Server.Core.Models.Spt.Mod;
using SemVerRange = SemanticVersioning.Range;
using SemVerVersion = SemanticVersioning.Version;

namespace AutoCompatFixture;

public class ModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "local.auto.fixture";
    public string Name { get; init; } = "AutoCompatFixture";
    public string Author { get; init; } = "HANA";
    public List<string>? Contributors { get; init; } = [];
    public SemVerVersion Version { get; init; } = new("3.0.0");
    public SemVerRange SptVersion { get; init; } = new("~5.0.0");
    public bool HasPrepatcher { get; init; } = false;
    public List<string>? Incompatibilities { get; init; }
    public Dictionary<string, SemVerRange>? ModDependencies { get; init; }
    public string? Url { get; init; } = null;
    public string License { get; init; } = "MIT";
}







