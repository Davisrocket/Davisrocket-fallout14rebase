// #Cythisiax Added - the fork resource root, moved out of Wizden's TestPair.cs unchanged
#nullable enable

namespace Content.IntegrationTests.Pair;

public sealed partial class TestPair
{
    // #Cythisiax Added - finds Content.FT14/Resources by walking up from the test binaries
    private static string FT14ResourceRoot()
    {
        var dir = new System.IO.DirectoryInfo(System.AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = System.IO.Path.Combine(dir.FullName, "Content.FT14", "Resources");
            if (System.IO.Directory.Exists(candidate))
                return candidate;

            dir = dir.Parent;
        }

        throw new System.IO.DirectoryNotFoundException("Could not find Content.FT14/Resources above the test binaries.");
    }
}
