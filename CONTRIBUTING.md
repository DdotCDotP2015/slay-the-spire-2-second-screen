# Contributing

Bug reports and ideas are welcome as [issues](https://github.com/DdotCDotP2015/slay-the-spire-2-second-screen/issues). For a larger change, open an issue first so we can agree on it before you put in the work.

## Rules

- **No game files, game art or decompiled code** in the repo, in issues or in pull requests. Screenshots are fine. The panel gets its art from the running game.
- **Stay within [Mega Crit's mod rules](https://megacrit.com/sts2-mod-rules/):** C# only, no native calls, no starting programs, no loading code at run time.
- **Don't repeat the top screen.** The panel shows what you can act on.
- **Act the way the game's own interface does,** after the game's own checks, so the panel can never do what a player could not.

## How it fits together

`mod/` is a C# mod that runs in the game. `panel/index.html` is the page on the bottom screen. They talk through DroidDeck, one line of text per message. [docs/approach.md](docs/approach.md) explains the choices, what went wrong along the way, and what has been tested.

## Build

The scripts are for macOS or Linux. These go in folders that git ignores:

- `tools/dotnet`: the [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0). Or point `DOTNET` at your own.
- `work/ref`: `sts2.dll` and `GodotSharp.dll` from your own copy of the game (`data_sts2_windows_x86_64/`).
- `tools/android/platform-tools`: [Android Platform Tools](https://developer.android.com/tools/releases/platform-tools), only for `deploy.sh`.
- `tools/droiddeck-ctl`: droiddeckctl from [DroidDeck](https://gitlab.com/droiddeck/DroidDeck), only for `deploy.sh`. Or point `DROIDDECKCTL` at it.

Then:

- `./build.sh` builds the mod and the package that carries it into `dist/`. With another game version's libraries in `work/ref-<version>`, it also checks that the mod's public calls fit that version.
- `./deploy.sh` builds and installs the package on a connected device; the game must be closed.
- `./deploy.sh --restart` does the same, then starts the game.
- `./deploy.sh --panel` installs only a changed panel, with the mod as last built; the game can stay open.

There is no automatic build on GitHub, because it would need the game's files. Say in your pull request what you tested, and on which device and game version.

**The key:** any app on the device can reach the mod's port, so DroidDeck gives the game a secret key and shows it when it connects. The mod refuses everything without it. If the game was not started from DroidDeck with the companion turned on, there is no key and the mod stays off.

## Releasing

The version is in `mod/SecondScreen.json`, `mod/SecondScreen.csproj` and `companion/companion.json`; `build.sh` stops if they differ. Never replace a file that has been released: raise the version.

`workshop/` is the folder for [Mega Crit's uploader](https://github.com/megacrit/sts2-mod-uploader); `./build.sh` fills its `content/`. It starts out private. `image.png` is drawn from `image.html` and holds no game art. Keep the `mod_id.txt` and `uploaded_content.txt` that the uploader adds.
