# How to build it

Findings from 29 December 2026. "Seen" means checked in the files on the Thor; "reported" means from someone else's docs or code. What has been run is listed under "Tested".

## What is on the Thor

- Slay the Spire 2 v0.115.0, the `public-beta` branch (it was v0.111.1 at first).
- The **Windows** build, run through Proton: `SlayTheSpire2.exe`, `data_sts2_windows_x86_64/` (seen).
- Godot 4.5.1 with .NET 9.0.7 (seen). Game logic is in `sts2.dll`, with public documentation beside it in `sts2.xml`.

## Shape

    game + our mod (C#)  --TCP lines, 127.0.0.1-->  DroidDeck  -->  panel page (HTML)

The same shape as the Void War companion. Only the game side changes: a normal mod in place of a patched game file.

- **Mod:** one folder, `mods/<id>/`, with `<id>.json` and `<id>.dll`. No game file is changed, and no `.pck` is needed.
- **Manifest:** `affects_gameplay: false`, `has_pck: false`.
- **Panel:** a DroidDeck companion package, as before. Since 0.7.0 it also carries the mod in `game/`: DroidDeck copies it into `mods/SecondScreen` when the companion is turned on and removes it when it is turned off.

## Decisions

1. **Our own small mod, not an existing one.** STS2MCP (MIT) and STS2-Agent already expose state and actions over HTTP, which proves the idea. They are built for AI players: no card art, and polling rather than pushing. STS2MCP is a useful reference for how each screen is read and driven.
2. **Plain TCP sockets, not `HttpListener`.** On Windows, .NET's `HttpListener` sits on the `http.sys` driver, which Wine only partly implements. DroidDeck's link takes TCP lines anyway.
3. **Read ten times a second, send only changes.** Simpler than following the game's events, and it misses nothing.
4. **Act the way the game's own UI does.** `CardModel.TryManualPlay`, `PlayerCmd.EndTurn` and `NPotionHolder.UsePotion`, after the game's own checks. All game access happens on the main thread. Commands that pick something name it (card id, round, potion name), so a late tap is refused instead of hitting something else.
5. **Art live from the game.** Cards are drawn by the game's own card scene in a hidden viewport, so numbers, upgrades and colours are always right. Icons come straight from their textures, as WebP. The panel keeps both in memory.
6. **Pick cards up in the game (0.3.0).** The panel does not repeat what the top screen shows, so targets are tapped there. The mod hands `NPlayerHand` the same input as the number keys 1 to 0: that way the card waits without a held pointer, while the way a mouse click starts it waits for the pointer to reach the play area. The mod leaves controller mode first, because there a touch cancels aiming. The panel shows as picked up whatever the game says is.
7. **One list for every choice (0.4.0).** `Choices.cs` turns the screen on top into one list of options, each with a number and what to do. The panel draws the list and sends back a number; the mod builds the list again and acts only if that number is still on it. The game's own answer to "which screen is on top" decides, so with the map, deck or settings open there is no choice to tap. Buttons are pressed as the game presses them; since 0.5.0 the merchant only gets a picture, because the shop was no easier to use on the panel.
8. **A few private members** are read with `UnsafeAccessor`: which cards in a grid are lit, whether a pick is final, which enemy is being aimed at, and the lists of cards and potions on screen. The game offers no other way to see them.
9. **The game's own look (0.5.0).** Boxes, buttons, the typeface (Kreon, from the game's font file) and the coloured words all come live from the running game. The panel stretches the boxes the way the game's scenes do. Each event's own box colour is mixed in by the mod.
10. **Aim, then confirm (0.5.0).** Aiming starts wherever the pointer was left. If that is not on an enemy, the mod moves the pointer to the leftmost one, so arrow, highlight and a later touch all behave normally. The second tap gives `NTargetManager` the game's own "select" input.
11. **The pictures of the merchant and the main menu** are stills of the live scene: the scenery is copied without its scripts into a hidden viewport, given the same animations, and drawn once.
12. **Stay within the Workshop rules** (<https://megacrit.com/sts2-mod-rules/>), so publishing stays possible: C# only, no native calls, no launching programs, no loading code at run time. The rules do not mention network ports.
13. **One file for both game versions (0.6.0).** Only members that v0.111.1 and v0.115.0 share are used; `NCardGrid.SortedCards` and `NPotionContainer.Holders` are new names for lists both versions keep, so those are read directly. `build.sh` builds against each version and stops unless the results are the same file. That proves the public members only; the names behind `UnsafeAccessor` have to be looked up in each version.
14. **A key for the port (0.6.0).** DroidDeck's `DROIDDECK_COMPANION_TOKEN`, sent by it as `auth <key>` through `link.hello`. Until then a client gets nothing, and it is dropped after three seconds. No key in the environment means no open port, so the mod does nothing on an ordinary PC.
15. **Held cards wait in the middle (0.6.1).** The game lets a picked-up card without a target follow the pointer, which stays wherever the top screen was last touched, often a corner. `Select` moves the pointer just above the hand first. Setting the card's place instead does not work: the game eases it back every frame and it stops halfway.
16. **The picked-up card lies on top (0.6.1).** It keeps its place, so the second tap lands on it, also along its old lower edge. The cards to its right close up and stay reachable; those to its left already are.
17. **The game decides the glow (0.6.1).** Red, gold and blue come from the card's own checks and the game's own colours. Red also shows on a card that can't be played.

## Risks

- Mods loading and the port being reachable under Proton: **proven on the Thor on 2026-12-29** with v0.111.1. Answers took 6 to 25 ms; a 1000 × 760 card picture took about 150 ms.
- **Game versions and saves.** The PC's save was format 27 (beta) and v0.111.1 uses 24. The first launch on the Thor, before the mod was allowed to load, rewrote it as 24 and dropped what it didn't know. Fixed the same day: the Thor moved to `public-beta` (v0.115.0, build 27301894, save format 27) and the save was restored from the backup. Both devices need the same branch.
- **Game updates break mods.** Existing mods needed fixes for v0.107, v0.111, v0.113, v0.114 and v0.115. Catch failures per screen so that one break does not take the panel down.
- **Don't also copy the mod into the game by hand.** DroidDeck keeps a file it replaces and puts it back when the companion is turned off, so the old mod would return.
- **Workshop and package together:** the game loads the newer version, or the one in `mods` when they are equal. Read in the game's code, not tried.
- **Modded saves are separate.** The game copies normal progress across on the first modded launch; after that the two do not mix (patch notes, v0.108.0 and v0.111.1).
- `ModStorage` and `extra_dlls` arrive in v0.115 (beta), which the Thor now runs.

## Things that bit us

- An atlas picture must be unpacked before cropping; cropping it while compressed gives an empty picture and no error.
- To put a picked card back, call `NSelectedHandCardContainer.DeselectCard`. `NPlayerHand.DeselectCard` does only half and logs a duplicate card.
- With a choice open over the fight, the game still says it is your turn. `GameState.CanAct` checks for that.
- Deleting `current_run.save` by hand does not last: Steam Cloud brings it back. Abandon the run in the menu.
- Steam may take ten seconds to close after the game. Wait for phase `IDLE`, start, then wait for `READY`. The Thor sleeps after a minute, and a sleeping Thor stays in `PREPARING`.
- A card grid keeps nodes only for the rows in view. For a card further down, the mod makes a holder for the click and throws it away.
- An event option that kills you is marked as an ordinary "proceed" option, so it needs its own rule for the second tap.
- The transform preview runs through random cards. The panel shows only the cards given up.
- Searching the scene tree inside every drawn card cost a late frame every few seconds in the shop. `GameState.Find` stops at a card.
- `-webkit-text-stroke` covers the letters on Android, whatever `paint-order` says. Outlined words need a second layer.
- An input event alone highlights an enemy, but the arrow follows the real pointer; `WarpMouse` moves that.
- A picture source that is kept must not hold on to a node: the node goes with its run. `Art.Offer` always keeps the newest source.
- A card can change between being asked for and being drawn. `CardPictures` works out its key again just before drawing, or the old key would keep the new numbers.
- Round numbers start again in every fight, so the panel forgets the ended round when a fight is over.
- Positions from `droiddeckctl ui dump` can be lower than what is drawn on the bottom screen. Tap by screenshot, or use `ui click`.
- The console's `room` and `event` commands do not close what is on top. Leave the Crystal Sphere or a forced pick first.

## Tested

0.7.0 on the Thor, v0.115.0, 29 December 2026, the one-step install, starting without a `mods` folder:

- Installing the package adds the mod; turning the companion off removes it and the `mods` folder; turning it on brings back the same files.
- The game loads the mod from there, the panel connects, shows a run and picks up a card.
- Installing the package again with the game open leaves the panel connected.
- Through DroidDeck's own menus: Remove takes the mod out of the game, Import brings the package in switched off, and the game's Bottom-screen companion setting switches it on and adds the mod.
- Not tested: the game's first-time question about mods, and a Workshop copy alongside.

0.6.2 on the Thor, same day and game version, after a full code review:

- By touch or by the panel's commands: a card that changed after it was asked for is refused under its old key and drawn under the new one; a potion aimed on the top screen is not taken for one cancelled earlier; a double tap on Confirm leaves the turn alone; End turn works in the fight after one that was won just after ending the turn; holding a card in a pack enlarges it; the empty bottle is still there after leaving a run and entering again. Also card reward, card packs and an upgrade grid of 20.
- Twelve pick-ups by touch cost 0 to 2 late frames in about 537; none late at rest (359). Commands sent from a script at the same time cost more, so time with touches only.
- No errors from the mod in the game log.
- Not tested: cards with a star cost, whose changed cost now also asks for a new picture.

0.6.1 on the Thor, same day and game version:

- Works: menu scenery when no run is open; empty bottles; the deck button, with the same cards in the same order as the game's deck screen; red glow out of arrows, with and without energy, going away when an arrow comes back; a card without a target held in the middle with the pointer left in four places along the left and right edges; nothing left hovering after Cancel; switching to a card on either side; the second tap; a hand of ten.
- In a browser: hands of one to ten, every card raised in turn; each second tap hit the raised card, and every other card kept a tappable part.
- No errors from the mod in the game log. Frame times were not measured again.

0.6.0 on the Thor, same day and game version:

- The key: DroidDeck 0.9.0 passes it to the game and the panel connects with it, also after a restart. On the device, a missing or wrong key, an HTTP request and a silent client got nothing and were closed. With the panel turned off in DroidDeck the mod logs "off" and opens no port.
- The rewritten parts: an aimed and an unaimed potion, an upgrade grid of 16 cards with the last one picked, up to its preview. Also an attack, and a card played by touch.
- 0 of 359 frames late in a fight. No errors from the mod in the game log.
- On the Mac: the same file comes out for v0.111.1 and v0.115.0, so every public member fits; private members were checked by name and type. How v0.111.1 behaves has not been seen.

0.5.0 on the Thor, same day and game version:

- By touch: two taps to attack, tapping elsewhere on either screen to put the card back, choosing the second enemy on the top screen (the next card then aims there too), an aimed potion, and taking over from a controller. Two taps sent at once also work.
- Seen: loot, card reward, upgrade with Back and Confirm, rest site, events, a lethal option, an Ancient, the merchant and the fake merchant with and without wares open.
- 1 of 1,436 frames late over a card reward, the shop and a fight. No errors from the mod in the game log.
- Not tested: aiming at allies, the Blitz merchant's room, languages that do not use Kreon.

0.4.0 on the Thor, same day and game version, in a throwaway modded run, with console commands to reach the rooms. Main paths by touch, the rest by sending the panel's commands:

- Rewards (gold, card, relic, potion with a full belt), card reward, rest and smith, upgrade, remove, transform two, enchant, card packs, any number of 15 cards with scrolling, shop and fake merchant, treasure, events, four Ancients, the lethal warning, an Attack Potion, and a pick from the discard pile during a fight. A room was also reached through the map itself.
- 718 of 718 frames on time with the shop open; one reading takes 2 to 6 ms. No errors from the mod in the game log.
- Not tested: choosing between several relics, Ancients that talk for more than one line, linked rewards, Blitz wares, multiplayer.

0.3.0 on the Thor, same day and game version, with real touches on both screens:

- Works: picking a card up from the panel, switching, putting back, Cancel, a tap on empty ground; aiming cards and a thrown potion at a chosen enemy; a card without a target played from either screen; a card picked up on the top screen showing on the panel; choosing a card to discard; ending the turn with a card picked up; taking over from controller mode; a hand of ten; five selections sent at once. No errors from the mod in the game log, and every frame on time in a six-second sample.
- A picked card rises on the panel but does not grow: an enlarged one covered its neighbours, and a tap meant for them put it back.
- Not tested: aiming at allies (multiplayer).

0.2.0 on the Thor, v0.115.0, 29 December 2026, as the Fool, with potions and extra cards from the developer console:

- Works: playing cards with and without a target, automatic target, end turn, energy, block, piles, powers, intents, arrows, one orb, stars; an aimed and an unaimed potion, discarding a potion; picking one card, any number, and one to upgrade; a hand of ten; winning a fight; refusing impossible or late commands; blocking play while a choice is open.
- 293 of 294 frames on time in a six-second sample during a fight.
- Not tested: pets (Necrobinder), more than two enemies, elites and bosses, playing as the other characters, multiplayer.

## Milestones

1. A mod that loads and sends "hello", version and current screen to a bare panel. **Done.**
2. Combat: hand with real art, energy, piles, end turn, targeting, potions. **Done in 0.2.0;** 0.3.0 moves targeting to the top screen.
3. Choices: card rewards, events, rest sites, shop, treasure, card selection. **Done in 0.4.0.**
4. Map and relic views. The deck came in 0.6.1.

## Sources

- Modding tutorial: <https://github.com/fresh-milkshake/Modding-Tutorial>
- STS2MCP: <https://github.com/Gennadiyev/STS2MCP>
- STS2-Agent: <https://github.com/CharTyr/STS2-Agent>
- Patch notes: <https://store.steampowered.com/news/app/2868840>
