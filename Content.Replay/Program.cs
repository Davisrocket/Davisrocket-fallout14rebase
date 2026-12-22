using Robust.Client;
using Robust.Shared; // #Cythisiax Added - MountOptions

namespace Content.Replay;

internal static class Program
{
    public static void Main(string[] args)
    {
        ContentStart.StartLibrary(args, new GameControllerOptions()
        {
            Sandboxing = true,
            ContentModulePrefix = "Content.",
            ContentBuildDirectory = "Content.Replay",
            DefaultWindowTitle = "SS14 Replay",
            UserDataDirectoryName = "Space Station 14",
            ConfigFileName = "replay.toml",
#if !FULL_RELEASE
            // #Cythisiax Added - second resource root in development builds; packaged builds merge it into Resources
            MountOptions = new MountOptions(new(), new() { "../../Content.FT14/Resources" })
#endif
        });
    }
}
