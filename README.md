# Slay the Spire 2 Second Screen

A bottom-screen companion for Slay the Spire 2 on the AYN Thor, running in DroidDeck. Sister project to `void-war-second-screen`.

Status: fights can be played from the bottom screen (0.3.0, for game version 0.115.0, the beta branch). Everything outside a fight is still done on the top screen. See [docs/approach.md](docs/approach.md).

## In a fight

- **Play a card:** tap it and the game picks it up. Then tap an enemy on the top screen. For a card without a target, tap the card again.
- **Change your mind:** tap another card to switch, or Cancel to put it back.
- **Read a card:** hold it. Tap a pile to see its cards.
- **Potions:** tap one, then Use or Discard. A thrown potion also takes its target from the top screen.
- **Choosing cards from your hand:** tap to pick, tap again to put back, then Confirm.
- "Choose on the top screen" means the game is offering cards that the panel does not show yet.

## Build and install

Needs the .NET 9 SDK in `tools/dotnet`, `sts2.dll` and `GodotSharp.dll` from the installed game in `work/ref`, and Android Platform Tools and droiddeckctl in `tools/`.

- `./build.sh`: builds the mod and the panel package into `dist/`
- `./deploy.sh`: builds and installs both on the connected Thor; the game must be closed
- `./deploy.sh --restart`: the same, then starts the game
- `./deploy.sh --panel`: only the panel; the game can stay open

**Saves:** keep the game on the Thor on the same Steam branch as on the PC. An older version rewrites a newer save in its older format, and Steam Cloud passes that on.

Game files, decompiled code and game art never go in this repo. The panel gets its art from the running game.
