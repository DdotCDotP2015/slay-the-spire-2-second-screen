# Slay the Spire 2 Second Screen

A bottom-screen companion for Slay the Spire 2 on the AYN Thor, running in DroidDeck. Sister project to `void-war-second-screen`.

Status: fights and the choices around them can be played from the bottom screen (0.5.0, for game version 0.115.0, the beta branch). The merchant, the map, the deck and relic views are on the top screen. See [docs/approach.md](docs/approach.md).

## In a fight

- **Play a card:** tap it and the game picks it up; an attack aims at an enemy by itself. Tap the card again to play it, or tap another enemy on the top screen.
- **Change your mind:** tap another card to switch, or anywhere else to put it back.
- **Read a card:** hold it. Tap a pile to see its cards.
- **Potions:** tap one, then Use or Discard. A thrown potion aims like a card: tap it again to throw it.
- **Choosing cards from your hand:** tap to pick, tap again to put back, then Confirm.

## Choices

Rewards, events, rest sites, treasure and every "choose a card" screen appear on the panel by themselves.

- **Final choices take two taps:** the first marks it, the second takes it. An event option that would kill you glows red and says so.
- **Rewards, Skip, Proceed, Back and Confirm take one tap.** So does picking cards when the game asks you to confirm afterwards.
- **Merchant:** shopping is done on the top screen; the panel shows the merchant.
- **Read a card:** hold it. A list that fades at the bottom scrolls.
- The Crystal Sphere game is played on the top screen.

## Build and install

Needs the .NET 9 SDK in `tools/dotnet`, `sts2.dll` and `GodotSharp.dll` from the installed game in `work/ref`, and Android Platform Tools and droiddeckctl in `tools/`.

- `./build.sh`: builds the mod and the panel package into `dist/`
- `./deploy.sh`: builds and installs both on the connected Thor; the game must be closed
- `./deploy.sh --restart`: the same, then starts the game
- `./deploy.sh --panel`: only the panel; the game can stay open

**Saves:** keep the game on the Thor on the same Steam branch as on the PC. An older version rewrites a newer save in its older format, and Steam Cloud passes that on.

Game files, decompiled code and game art never go in this repo. The panel gets its art from the running game.
