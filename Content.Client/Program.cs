using Robust.Client;

namespace Content.Client
{
    internal static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            // #Cythisiax Added - mount Content.FT14/Resources as a second resource root in development runs.
            // Packaged builds merge both roots into one Resources folder instead.
#if FULL_RELEASE
            ContentStart.Start(args);
#else
            var options = new GameControllerOptions();
            options.MountOptions.DirMounts.Add("../../Content.FT14/Resources");
            ContentStart.StartLibrary(args, options);
#endif
        }
    }
}
