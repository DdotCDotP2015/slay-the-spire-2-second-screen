# Slay the Spire 2 Second Screen

A second screen companion app for dual screen devices using [DroidDeck](https://gitlab.com/droiddeck/DroidDeck). Built and tested on AYN Thor Max.

Moves all frequent actions to the bottom screen so you can use them more naturally, you can still use the controller style controls of your handheld as well.

![Both screens of the Thor: a card aimed at an enemy on top, the same card raised in the hand below](docs/screenshot.png)

## What you need

- An AYN Thor with DroidDeck. Other dual-screen devices may work but I've not tested it.
- Slay the Spire 2 on Steam, installed in DroidDeck. Made for v0.115.0, the beta branch. It should also run on v0.111.1, but again I've not tried.

Multiplayer has not been tested.

## Install

Everything is in one file, `sts2-second-screen.ddcompanion`, on the [Releases page](https://github.com/DdotCDotP2015/slay-the-spire-2-second-screen/releases).

1. Close the game. Put the file in `Download/DroidDeck/Companions` on the device.
2. With Steam running in DroidDeck, open Companion on the bottom screen, scroll down to Import and tap Import beside the file.
3. In DroidDeck's Library, hold the game to open its page. Under Launch > Settings > Bottom-screen companion, pick Slay the Spire 2 Second Screen. DroidDeck puts the mod in the game's `mods` folder.
4. Start the game from DroidDeck. The first time, the game asks whether mods may load; allow them and start it again.

Turning the companion off takes the mod out again. If the mod is also installed from the Steam Workshop (not yet submitted), the game should load the newer of the two.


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
- **Read a card:** hold it. A list that fades at the bottom scrolls.

## Something wrong, or an idea?

If the panel stays empty, check that the companion is turned on and that you started the game from DroidDeck after turning it on. Otherwise [open an issue](https://github.com/DdotCDotP2015/slay-the-spire-2-second-screen/issues/new/choose). To build it or change it, see [CONTRIBUTING.md](CONTRIBUTING.md).

## Licence

[MIT](LICENSE), for the code in this repo. Slay the Spire 2 and its art belong to Mega Crit. This is a fan project, not made or endorsed by Mega Crit or DroidDeck.
