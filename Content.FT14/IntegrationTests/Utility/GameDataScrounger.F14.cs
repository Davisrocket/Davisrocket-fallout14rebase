// #Cythisiax Added - the fork content scroungers, moved out of Wizden's GameDataScrounger.cs and GameDataScrounger.Files.cs unchanged
#nullable enable
using System.IO;
using System.Linq;
using System.Reflection;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Utility;

public static partial class GameDataScrounger
{
    // #Cythisiax Added - ids of one prototype kind from Content.FT14's prototypes, which load into the game too.
    // Opt-in per test (the guidebook test uses it): the fork's other content has not been checked by these
    // per-prototype tests yet, so turning it on for every test at once is tracked as its own work.
    public static string[] Ft14PrototypesOfKind<T>()
        where T : IPrototype // #Cythisiax Edited - same kind rule as PrototypesOfKind<T>
    {
        var kind = typeof(T).GetCustomAttribute<PrototypeAttribute>() is { Type: { } ty }
            ? ty
            : PrototypeUtility.CalculatePrototypeName(typeof(T).Name);
        var dir = Path.GetFullPath($"{ContentResources()}/../Content.FT14/Resources/Prototypes");
        if (NoScrounging || !Directory.Exists(dir))
            return [];
        return Directory.EnumerateFiles(dir, "*.yml", SearchOption.AllDirectories)
            .SelectMany(f => IndexPrototypesIn(f))
            .Where(p => p.type == kind)
            .Select(p => p.id)
            .Distinct()
            .Order()
            .ToArray();
    }

    // #Cythisiax Added - same as FilesInDirectoryInVfs, but for Content.FT14/Resources (fork content, mounted at the
    // VFS root like Resources), so tests that walk files on disk also cover the fork's maps.
    public static ResPath[] Ft14FilesInDirectoryInVfs(string location, string pattern, bool recursive = true)
    {
        Assert.That(location, Does.StartWith("/"), "Path must be rooted.");
        var resBasePath = Path.GetFullPath($"{ContentResources()}/../Content.FT14/Resources");
        var path = $"{resBasePath}{location.TrimEnd('/')}";
        if (NoScrounging || !Directory.Exists(path))
            return [];

        return Directory.EnumerateFiles(path,
                pattern ?? "*",
                recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly)
            .Select(x => ResPath.FromRelativeSystemPath(x.Remove(0, resBasePath.Length)))
            .ToArray();
    }
}
