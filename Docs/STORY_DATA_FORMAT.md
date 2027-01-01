# Story data format

Each chapter is one JSON file in `Assets/Game/Resources/Story/`, named after its `id` (`chapter1.json`).
Adding or changing story needs no code. After any change, run `Seven Dawns > Check Story Data` in the
Editor menu, or the tests in `Assets/Game/Tests`. A new chapter file must also be added to the list in
`CampaignTests.cs` and `BuildTools.cs`.

## Chapter

| Field | Meaning |
|---|---|
| `id` | File name without `.json` |
| `number`, `title` | Shown on the chapter card and the recap |
| `start` | Id of the first node |
| `nextChapter` | Id of the chapter that follows. Empty on the last chapter |
| `recap` | Lines for the chapter-complete screen: `conditions` and `text`. A line is shown when its conditions hold |
| `nodes` | The list of nodes |

## Node

Every node has an `id` and a `type`. Optional on all types:

| Field | Meaning |
|---|---|
| `background` | Art id of the scene (`BG_SHELTER`) |
| `effects` | Applied once, on entering the node |
| `next`, `branches` | Where the story goes next (see below) |
| `fx` | Screen effects on entering: `shake`, `flicker`, `flash` |
| `sfx`, `vo` | Sound and voice clip ids played on entering |
| `view` | `peephole` on a `beat` shows the scene through a door viewer. `plan` on a `choice` draws the options as rooms on a floor plan. `lock` on a `timing_ring` minigame shows a padlock instead of the breaker panel |

| Type | What the player sees | Extra fields |
|---|---|---|
| `card` | Chapter title card | `text` (for example "Day 1") |
| `beat` | Illustration and caption, tap to continue | `text`, `characters` (art ids, each with an optional look: `CHR_JUNO scared`) |
| `chat` | Message bubbles that arrive one at a time | `speaker` (header), `lines` (`speaker`, `text`, `failed`). Speaker `You` is the player; an empty speaker is a small note; `failed` marks a message as not delivered. With `options`, the options are the replies the player can send |
| `choice` | 2 or 3 columns | `text`, `options`, and for a timed choice `timer` (seconds) with `defaultOption` |
| `minigame` | A minigame; its score picks the outcome | `minigame`, `title`, `text` (instruction), `settings`, `options` (outcomes) |
| `rations` | Night rations table. Serving ends the day | `text` (header) |
| `event` | One random event from `events.json`, or nothing | `chance` (0 to 1; leave out for "always") |
| `gate` | Nothing: applies its effects and moves straight on | Used to branch on the state, or to apply effects in one branch only |
| `chapterEnd` | Recap, and the wait for the next chapter | `text` (cliff-hanger) |
| `ending` | Ending screen | `ending` to name the ending outright; left out, the rules in `endings.json` pick it |

### Where a node goes next

1. A chosen option's own `next`, if it has one.
2. Otherwise the first entry in `branches` whose `conditions` all hold.
3. Otherwise the node's `next`.

### Option

`id`, `title`, `subtitle`, `tags`, `effects`, `next`, `icon` (art id of the picture on the card). An option with `conditions` that do not hold is
shown locked, with `lockedReason` as its text.

The cost and reward pills are read from the option's effects (`water +4` shows as "+4 Water"), so
do not type numbers into `tags`. Use `tags` only for words, such as "Door holds".

## Effects

| Effect | Example |
|---|---|
| Change a number | `water +4`, `hope -1`, `noise +2`, `trust +1` |
| Use a number from the balance sheet | `water +$haul_great`, `food -$ration_full` |
| Move the clock | `time 19` (set the hour of the day), `hour +2` |
| Set or clear a flag | `flag stash_hidden`, `unflag stash_hidden` |
| Party | `join juno`, `leave victor`, `health juno -1`, `health all +1` (everyone but the dog) |
| Roll a number from 0 to 99 | `roll`, then branch on `roll < 50` |
| Sound | `music MUS_DREAD`, `ambience AMB_STREET`, `music none` |

Numbers: `water`, `food`, `batteries`, `medicine` (never below 0), `hope`, `noise` (0 to `meter_max`),
`trust`, `day`, `hour`. The day moves on when a `rations` node is served.

A companion whose health reaches 0 is lost: they leave the party, Hope drops by `companion_death_hope`,
and the flag `lost_<id>` is set.

## Conditions

`flag radio_fixed`, `!flag has_flare`, `has juno`, `!has victor`, `batteries >= 1`, `health nadia >= 2`,
`people >= 2` (the party without the dog), `roll < 50`. Comparisons: `>=`, `<=`, `>`, `<`, `==`.

## Minigames

```json
{
  "id": "c1_grab", "type": "minigame", "minigame": "match3", "title": "Supply grab",
  "text": "Line up three. Fill the **water** and **food** bags.",
  "settings": ["time $match3_time", "quota_water $match3_quota", "quota_food 9"],
  "options": [
    { "id": "great", "title": "Great haul", "minScore": 100, "effects": ["water +$haul_great"] },
    { "id": "good", "title": "Decent haul", "minScore": 60, "effects": ["water +$haul_good"] },
    { "id": "poor", "title": "Poor haul", "minScore": 0, "effects": ["water +$haul_poor"] }
  ],
  "next": "c1_shelter"
}
```

The options are the outcomes. The minigame ends with a score, and the first outcome whose `minScore`
the score reaches is taken, so list them from the highest `minScore` down and end with `minScore` 0.
An outcome can have its own `next`. The last outcome is the one a failed try gets.

`settings` set the difficulty: `name number`, or `name $key` to read the balance sheet. A setting left
out uses the minigame's own default. `time` is the timer in seconds for every minigame (0 = no timer).
The setting names each minigame reads are at the top of its script in
`Assets/Game/Scripts/Game/Minigames/`.

| `minigame` | The player | Score |
|---|---|---|
| `match3` | Swaps tiles to line up three | Percent of the quotas filled |
| `timing_ring` | Taps when the needle is on the target | 1 won, 0 lost |
| `drag_drop` | Drags each item to the zone | 1 everything placed, 0 time ran out |
| `hotspot` | Searches the places that glint | Percent of the things found |
| `wires` | Joins each wire to its pair | 1 or 0 |
| `whack` | Hits each hand before it gets in (always a 3 by 3 vent) | 1 or 0 |
| `rapid_tap` | Taps fast to fill a bar | 1 or 0 |
| `hold_fill` | Holds to pour, lets go in the band | Percent of the jugs filled |
| `light_code` | Watches a code of short and long flashes, then sends it back | 1 or 0 |

A `minigame` id that is not built shows a stand-in screen where the tester picks the outcome.
In development builds every minigame also has SKIP buttons, one per outcome.

Help for players: after a failed try the player can watch an ad to try once more. After `assist_fails`
failed tries at the same minigame, across runs, a "SKIP THIS ONE" button appears. The setting
"Easy minigames" gives `assist_time_percent` of the time.

## Endings

`Assets/Game/Resources/Story/endings.json` has two lists.

| List | Fields |
|---|---|
| `endings` | `id`, `title`, `tone` (shown above the title), `art` (art id), `text` |
| `rules` | `ending` and `conditions`. The first rule whose conditions all hold picks the ending, so order matters. The last rule has no conditions |

Chapter 5 sets the flags the rules read: `signalled`, `stayed_behind`, `left_someone`.

## Random events and fail states

`Assets/Game/Resources/Story/events.json` has two lists.

| List | Fields |
|---|---|
| `events` | `id`, `text`, `weight` (1 or more; higher is more likely), `conditions`, `effects` |
| `failures` | `id` (`wasted` or `overrun`), `title`, `text` for the game over screen |

An `event` node picks one event whose conditions hold and that has not happened yet in this run.
If none is left, or the node's `chance` misses, the story moves straight on.

The run is lost when the player's health reaches 0 (`wasted`) or noise reaches `noise_overrun`
(`overrun`). The player can then retry from the start of the chapter.

## Shop

`Assets/Game/Resources/Story/shop.json`: `items`, each with `id`, `title`, `text`, `cost` (tokens),
`limit` (how many can be bought in one chapter) and `effects`.

## Balance sheet

`Assets/Game/Resources/Balance/balance.csv` holds every tuning number: starting supplies, ration sizes,
noise thresholds, minigame difficulty and rewards, token amounts, the wait before a chapter. Columns
are `key,value,note`; values are whole numbers. Add a row and any effect, condition or setting can use
it as `$key`.

After changing it, run `Seven Dawns > Play 1000 Runs By Bot` to see what the change does to the
survival rate. The test `CampaignTests` fails when a careful first-time player is rescued in fewer
than 45% or more than 65% of runs.

## Caption text

| Markup | Result |
|---|---|
| `**word**` | Highlighted keyword |
| `!!word!!` | Danger keyword |
| `{name}` | The player's name |

## Art and sound

Pictures live anywhere under `Assets/Art`, and the file name is the id (`BG_SHELTER.png`, `JUNO_SCARED.png`).
When a picture is added, moved or removed the Editor sets its import settings and rebuilds
`Assets/Game/Resources/ArtLibrary.asset`, the list the game reads. `Seven Dawns > Refresh Art` does it by hand.
Names must be unique, except in `UI Pack`, where the id is `folder/file` (`Game Icons/home`) and only the
pieces listed in `ArtLibrary.UiPieces` are taken. A picture that does not exist shows as a flat colour with
its id, and `Seven Dawns > Check Story Data` lists it.

| File | Where it shows |
|---|---|
| `BG_<NAME>` | Scene background, cropped to fill the screen. `BG_TITLE`, if added, replaces the roof on the title screen |
| `CHR_<NAME>` | Standing character in a scene |
| `<NAME>_<LOOK>` | The same character with another face or pose (`ELIAS_SCARED`, `ELIAS_RUN`) |
| `<NAME>_WEAK`, `<NAME>_CRITICAL` | Drawn by itself when that person's health is low |
| `<NAME>_PORTRAIT` | Status bar, chat, rations, chapter end |
| `END_01` to `END_07` | Ending screen and gallery |
| `ICON_<NAME>`, `TILE_<NAME>`, `SHOP_<ID>` | Supplies, matching tiles, shop rows |
| `SEARCH_`, `VENT_`, `JUGS_`, `SIGNAL_`, `RADIO_`, `GENERATOR_`, `MATCH_` and the rest of `Mini Games` | Minigames; each script names its own |

In `characters`, `"CHR_ELIAS"` is the plain figure and `"CHR_ELIAS scared"` gives it a look.

Sound goes in `Assets/Game/Resources/Audio/` with the id as its name (`MUS_DREAD.ogg`, `SFX_ALARM.wav`).
Until a file exists a made-up tone plays.

What is still missing is in [ART_MISSING.md](ART_MISSING.md).

## Translation

Interface text is looked up by its English wording. `Seven Dawns > Write Translation Template` writes
`Assets/Game/Resources/Text/ui_template.csv`; copy it to `ui_<language>.csv` and fill in the second
column. Story files are read from `Assets/Game/Resources/Story/<language>/` when a translated copy is
there, and from `Story/` otherwise. The language is the `language` field of the profile (`en` by default);
there is no language picker in the settings yet. Text that is built from several pieces in code may
not be in the template.
