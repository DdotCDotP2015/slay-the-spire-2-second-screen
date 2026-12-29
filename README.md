# Slay the Spire 2 Second Screen

A bottom-screen companion for Slay the Spire 2 on the AYN Thor, running in DroidDeck. Sister project to `void-war-second-screen`.

![Both screens of the Thor: a card aimed at an enemy on top, the same card raised in the hand below](docs/screenshot.png)

Status: fights and the choices around them can be played from the bottom screen (0.7.0, for game version 0.115.0, the beta branch; it also builds for 0.111.1, where it has not been run yet). The merchant, the map and the relics are on the top screen. See [docs/approach.md](docs/approach.md).

## In a fight

- **Play a card:** tap it and the game picks it up; an attack aims at an enemy by itself. Tap the card again to play it, or tap another enemy on the top screen.
- **Change your mind:** tap another card to switch, or anywhere else to put it back.
- **Read a card:** hold it. Tap a pile, or the deck beside the discard pile, to see its cards.
- **Potions:** tap one, then Use or Discard. A thrown potion aims like a card: tap it again to throw it.
- **Choosing cards from your hand:** tap to pick, tap again to put back, then Confirm.

## Choices

Rewards, events, rest sites, treasure and every "choose a card" screen appear on the panel by themselves.

- **Final choices take two taps:** the first marks it, the second takes it. An event option that would kill you glows red and says so.
- **Rewards, Skip, Proceed, Back and Confirm take one tap.** So does picking cards when the game asks you to confirm afterwards.
- **Merchant:** shopping is done on the top screen; the panel shows the merchant.
- **Read a card:** hold it. A list that fades at the bottom scrolls.
- The Crystal Sphere game is played on the top screen.

## Install

Everything is in one file, `sts2-second-screen.ddcompanion`: the panel and the game mod.

1. Close the game. Put the file in `Download/DroidDeck/Companions` on the device.
2. With Steam running in DroidDeck, open Companion on the bottom screen, scroll down to Import and tap Import beside the file.
3. In DroidDeck's Library, hold the game to open its page. Under Launch > Settings > Bottom-screen companion, pick Slay the Spire 2 Second Screen. DroidDeck puts the mod in the game's `mods` folder.
4. Start the game from DroidDeck. The first time, the game asks whether mods may load; allow them and start it again.

Turning the companion off takes the mod out again. The game keeps modded progress apart from normal progress, and copies the normal progress across the first time. If the mod is also installed from the Steam Workshop, the game loads the newer of the two.

## Build

Needs the .NET 9 SDK in `tools/dotnet`, `sts2.dll` and `GodotSharp.dll` from the installed game in `work/ref`, and Android Platform Tools and droiddeckctl in `tools/`.

- `./build.sh`: builds the mod and the package that carries it into `dist/`. With another game version's libraries in `work/ref-<version>`, it also checks that the mod's public calls fit that version
- `./deploy.sh`: builds and installs the package on the connected Thor; the game must be closed
- `./deploy.sh --restart`: the same, then starts the game
- `./deploy.sh --panel`: only a changed panel, with the mod as last built; the game can stay open

**The key:** any app on the device can reach the mod's port, so DroidDeck gives the game a secret key and shows it when it connects. The mod refuses everything without it. If the game was not started from DroidDeck with the companion turned on, there is no key and the mod stays off. After installing the companion, start the game again.

**Saves:** keep the game on the Thor on the same Steam branch as on the PC. An older version rewrites a newer save in its older format, and Steam Cloud passes that on.

## Publishing

`workshop/` is the folder for [Mega Crit's uploader](https://github.com/megacrit/sts2-mod-uploader); `./build.sh` fills its `content/`. The title, text, tags and picture are in there; it starts out private. `image.png` is drawn from `image.html` and holds no game art. Keep the `mod_id.txt` and `uploaded_content.txt` that the uploader adds. The rules are at <https://megacrit.com/sts2-mod-rules/>.

Game files, decompiled code and game art never go in this repo; the screenshot is the only picture of the game. The panel gets its art from the running game.

## Licence

[MIT](LICENSE), for the code in this repo. Slay the Spire 2 and its art belong to Mega Crit. This is a fan project, not made or endorsed by Mega Crit or DroidDeck.
