# Missing art

Checked on 2027-01-01 against `Assets/Art`. Every picture the story, minigames, endings and shop name
exists, so nothing on screen is a coloured block. What is left is below.

To add a picture, drop a PNG with the name given anywhere in `Assets/Art`. The game finds it by name.
Rows marked "then tell the code" need a small change as well.

## Needed before release

| Picture | Size | Used for | What shows now |
|---|---|---|---|
| `BG_TITLE` | 1080x1920, room for the logo in the top half | Title screen | The roof at dusk (`BG_ROOF`) |
| App icon in two layers, front and back | 432x432 each, subject inside the middle 264 | Android home screen (then set in Player Settings) | `APP_ICON`, which Android shrinks into its own shape |
| Splash picture or studio logo | about 1024 wide, transparent | While the app starts (then set in Player Settings) | Unity's own splash |
| Store pictures: feature graphic and screenshots | 1024x500, and 1080x1920 for each screenshot | Store page | Nothing |

## Would make scenes match the words

| Picture | Size | Used for | What shows now |
|---|---|---|---|
| `BG_HARDWARE` | 1080x1920 | Chapter 4, the hardware shop (then tell the code) | The street |
| `ICON_FLARE` | 256x256 | The flare found in chapter 4 (then tell the code) | No picture, only words |
| Roof lit by a red flare | 1080x1920 | Chapter 5, the flare signal (then tell the code) | The plain roof |
| Victor's pack or an open bag of stolen food | 512x512 | Chapter 4, Victor leaving | The sack from the search minigame |
| Cold cloths, and a clock on a wall | 512x512 each | Chapter 4, the fever choices | The water and clock icons |
| Open and shut shelter door | 512x512 each | "Open it" and "Keep it shut" choices | White padlock icons |
| A picture for each way to lose | 1080x800 | "Wasted away" and "Overrun" screens | Elias in critical health, and the group of dead |

## Interface

The UI pack has blue buttons and white icons only. These parts are made by tinting its square button:

- Panel, caption box and pop-up frame in the metal-and-yellow look of the minigames
- Chat bubbles, left and right
- Timer bar: frame and fill
- Black mask with a round hole for the door viewer (drawn by code now)
- A display font with a clear 5 and X. In the pack's font, 5 looks like S and X looks like H

## Nice to have

- More poses for Biscuit (sitting, barking, asleep) and single dead figures. Each has one drawing now.
- A portrait or radio picture for Sparrow. Sparrow is only a voice, so a signal icon shows.

## Problems in the art you supplied

- **The city differs.** The logo, app icon and endings show a burning ruin. `BG_ROOF` and `BG_STREET` show a whole city.
- `SEARCH_CRATE.png` has a stray black mark under the crate.
- The target on the needle and pouring minigames is green, so the instructions now say "green", not "yellow".

## Supplied but not used

- `EmotesPack.png`: small pixel art (192x190) that clashes with the drawn style.
- Most of the UI pack. Only the pieces listed in `ArtLibrary.UiPieces` go into the game.
- The 20 zip files in `Assets/Art` (34 MB). Their pictures are unpacked beside them, so the zips can be deleted.

## Sound (not in the Art folder)

No sound file exists yet; the game plays made-up tones. Files go in `Assets/Game/Resources/Audio/`.

- Music: `MUS_TITLE`, `MUS_SHELTER`, `MUS_TENSE`, `MUS_DREAD`, `MUS_CHASE`
- Background sound: `AMB_DEPOT`, `AMB_SHELTER`, `AMB_STREET`, `AMB_ROOF`
- Effects: `SFX_TAP`, `SFX_GAIN`, `SFX_LOSS`, `SFX_HIT`, `SFX_MISS`, `SFX_SUCCESS`, `SFX_FAIL`, `SFX_ALARM`, `SFX_TOAST`
- Voices: none recorded
