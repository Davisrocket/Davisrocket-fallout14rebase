// #Cythisiax Added - copy of the engine's AssetPassZipWriter that stores already-compressed files as they are.
// Music, sounds, pictures and fonts are already squashed, so zipping them again only burns time on one core
// for almost no size. Everything else still gets compressed. Lives here so the RobustToolbox submodule stays untouched.

using System.IO.Compression;
using Robust.Packaging.AssetProcessing;

namespace Content.Packaging;

public sealed class F14AssetPassZipWriter : AssetPass
{
    private static readonly HashSet<string> AlreadyCompressed = new(StringComparer.OrdinalIgnoreCase)
    {
        ".ogg", ".png", ".jpg", ".jpeg", ".webp", ".gif", ".sf2", ".ttf", ".otf", ".zip", ".mp3",
    };

    public ZipArchive Archive { get; }

    public CompressionLevel Compression { get; set; } = CompressionLevel.Optimal;

    public F14AssetPassZipWriter(ZipArchive archive)
    {
        Archive = archive;
    }

    private CompressionLevel LevelFor(string path) =>
        AlreadyCompressed.Contains(Path.GetExtension(path)) ? CompressionLevel.NoCompression : Compression;

    protected override AssetFileAcceptResult AcceptFile(AssetFile file)
    {
        switch (file)
        {
            case AssetFileDisk:
            {
                // read outside the lock so disk reads stay parallel
                using var fs = file.Open();
                using var ms = new MemoryStream((int) fs.Length);
                fs.CopyTo(ms);
                ms.Position = 0;

                lock (Archive)
                {
                    var entry = Archive.CreateEntry(file.Path, LevelFor(file.Path));
                    using var entryStream = entry.Open();
                    ms.CopyTo(entryStream);
                }

                break;
            }

            default:
            {
                lock (Archive)
                {
                    var entry = Archive.CreateEntry(file.Path, LevelFor(file.Path));
                    using var entryStream = entry.Open();
                    file.Open().CopyTo(entryStream);
                }

                break;
            }
        }

        return AssetFileAcceptResult.Consumed;
    }
}
