# Fallout14

Fallout14 is a Fallout roleplay server for [Space Station 14](https://spacestation14.com). Medium roleplay, English,
set in the year 2296.

This repo is the game: upstream [Space Station 14](https://github.com/space-wizards/space-station-14) (we call it
Wizden here), with everything Fallout14 adds kept in one folder, [`Content.FT14`](Content.FT14).

## Links

- Play: `ss14://play.fallout14.com` (paste it into the Space Station 14 launcher's direct connect)
- Discord: https://discord.gg/Fes5n9hUes
- Wiki: https://wiki.fallout14.com
- Website: https://www.fallout14.com

## Where we come from

1. [Nuclear 14](https://github.com/Vault-Overseers/nuclear-14) brought Fallout to Space Station 14, on a codebase that
   later moved to [Einstein Engines](https://github.com/Simple-Station/Einstein-Engines).
2. [Misfits: Nuclear Wasteland](https://github.com/Misfit-Sanctuary/nuclear-14) grew out of Nuclear 14.
3. [Fallout14](https://github.com/fallout14/fallout14) grew out of Misfits, and is the server you may have played on.
4. This repo is Fallout14 rebuilt on current Wizden. Our own content was moved over piece by piece onto Wizden's
   systems, and the Einstein Engines layer was left behind.

We did that so the game stays current. Wizden's fixes and features can be merged in regularly, as long as our work
stays out of Wizden's files. The rules below exist to protect that.

Thank you to everyone who worked on the projects above. Credits for sprites, sounds and maps sit next to the files.

## Contributing

Bug reports and suggestions go in the Discord. Pull requests are welcome. If it's anything big, talk to us in the
Discord first.

### The one rule

**Fallout14 work goes in `Content.FT14`. Wizden's files stay Wizden's.**

Every line we change in a Wizden file is a line that can clash the next time we merge upstream. New files in
`Content.FT14` never clash.

### Where things go

| What | Where |
|---|---|
| Server, shared and client code | `Content.FT14/Server/_ft14`, `Content.FT14/Shared/_ft14`, `Content.FT14/Client/_ft14` |
| Database tables | `Content.FT14/ServerDatabase/_ft14` |
| Integration tests | `Content.FT14/IntegrationTests` |
| Entities, jobs, loadouts and other YAML | `Content.FT14/Resources/Prototypes/_ft14` |
| Sprites | `Content.FT14/Resources/Textures/_ft14` |
| Sounds | `Content.FT14/Resources/Audio/_ft14` |
| Text shown to players | `Content.FT14/Resources/Locale/en-US` |
| Maps | `Content.FT14/Resources/Maps/_ft14` |
| Renamed or removed entity ids | `Content.FT14/Resources/Migrations` |

There is one `_ft14` folder. Please don't add a new underscore folder for each fork you bring something from; put the
credit in the file instead.

### How Content.FT14 plugs into Wizden

- **Code** is compiled into the normal assemblies. `Content.FT14/Server` becomes part of `Content.Server`, and the
  same goes for `Shared`, `Client`, `ServerDatabase` and `IntegrationTests`. There's no separate project or DLL, so
  our code can use anything in the matching Wizden project, `partial` classes included.
- **Resources** are a second resource folder. Running from source loads it next to `Resources`, and packaging merges
  the two. Don't use a path that already exists in `Resources`.

### Changing how Wizden behaves

Use the first option on this list that does the job.

1. **Data.** Add your own prototype, or a child of Wizden's, in `Content.FT14/Resources`.
2. **Your own component and system** that listen to events Wizden already raises. Most features need nothing more.
3. **A partial class.** To add a method or a field to a Wizden class, add a file in `Content.FT14` with the same
   namespace and `partial class`. Name it after the original, like `SharedGunSystem.F14.cs`.
4. **A hook.** If Wizden's code really has to do something different at one spot, change one line there to call your
   method, and keep the method in `Content.FT14`.

A hook looks like this. In Wizden's file:

```csharp
// #YourName Edited - shots start at the barrel tip, see SharedGunSystem.F14.cs
fromCoordinates = GetMuzzleCoordinates(user, gunUid, fromCoordinates, toCoordinates);
```

And in `Content.FT14/Shared/_ft14/Weapons/Ranged/SharedGunSystem.F14.cs`:

```csharp
namespace Content.Shared.Weapons.Ranged.Systems;

public abstract partial class SharedGunSystem
{
    private EntityCoordinates GetMuzzleCoordinates(EntityUid user, EntityUid gunUid, EntityCoordinates from, EntityCoordinates to)
    {
        // all of the actual work
    }
}
```

When you do touch a Wizden file:

- Keep it to a line or two, and leave the code around it alone. No reformatting, renaming or tidying.
- Mark it with a comment saying who, what and why: `// #YourName Added - reason`. Use `Added`, `Edited`, `Fixed` or
  `Removed`. In YAML it's `# #YourName Added - reason`.
- If the change would be good for every Space Station 14 server, send it to
  [Wizden](https://github.com/space-wizards/space-station-14) too. Once they merge it, we no longer have to carry it.

Some more things that save review time:

- Use Wizden's systems instead of bringing in another fork's version of the same thing.
- Players get gear through the loadout system. Please ask before adding crafting recipes, lathe recipes or blueprints
  for gear.
- Never edit `RobustToolbox`. It's the engine, and we use it unchanged.

### Pull requests

- Work on a branch of your fork, not on `master`.
- Say what changed and how you tested it. Add a screenshot or a clip for anything you can see in game.
- Add a changelog for anything players will notice. The pull request template shows how.
- Sprites and sounds need their author, source and license in `meta.json` or `attributions.yml`.
- The checks have to pass: build, tests, YAML linter, and the sprite and map validators.

## Building it yourself

You need [Git](https://git-scm.com), [Python 3](https://www.python.org/downloads/) and the
[.NET 10 SDK](https://dotnet.microsoft.com/download).

```sh
git clone https://github.com/fallout14/fallout14rebase.git
cd fallout14rebase
python RUN_THIS.py
dotnet build
```

`RUN_THIS.py` downloads the engine. Then start `runserver` and `runclient` (`.bat` on Windows, `.sh` on Linux) and
connect the client to `localhost`.

If you'd rather work in an IDE, open `SpaceStation14.slnx` in Rider or Visual Studio. Wizden's
[developer docs](https://docs.spacestation14.com/) apply here too.

## Fan project, non-profit

Fallout14 is an unofficial, non-profit fan project. It is not affiliated with, endorsed by, or connected to Bethesda
Softworks, ZeniMax Media or Microsoft. Fallout and the related names, logos and marks are trademarks of Bethesda
Softworks LLC, and all rights to them stay with their owners.

Everything here is made by volunteers in their own time. If you hold rights to something in this repo and want it
changed or removed, contact us on the Discord or open an issue, and we'll deal with it quickly.

## License

- Wizden's code is under the [MIT license](LICENSE.TXT).
- Code in `Content.FT14` is under the [GNU AGPLv3](Content.FT14/LICENSE-AGPLv3.txt) unless a file says otherwise. Much
  of it comes from projects that use that license.
- Sprites, sounds and maps carry their own license in the `meta.json` or `attributions.yml` next to them, mostly
  Creative Commons. Many are non-commercial (CC-BY-NC-SA) and can't be used in anything that makes money.
