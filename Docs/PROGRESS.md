# Progress

Tracks the phases of `DEVELOPMENT_PHASES.md`. Updated at the end of each phase.

| Phase | State | Notes |
|---|---|---|
| 0 Pre-production | Done | Story approved 2026-12-30. Unity 6000.0.70f1, 2D URP, portrait. |
| 1 Narrative engine | Done | Data-driven chapters, save/resume, debug menu. |
| 2 Resources and survival | Done | Balance sheet, clock, HUD, rations forecast, events, fail states. |
| 3 Minigame framework + 3 | Done | Shell, match-3, timing ring, drag to zone. All three run in Chapter 1. |
| 4 Vertical slice | Done with placeholders | Final art is in, loaded by file name from Assets/Art. Audio loads by id from Resources/Audio; stand-ins until files exist. Caption reveal, fades, shake, flicker, puppets, music crossfade, settings menu, recap. |
| 5 Remaining systems | Done | Chat replies and failed sends, peephole view, floor-plan choice, six more minigames (hotspot, wires, whack, rapid tap, hold to fill, light code), ending rules in endings.json, ending screen, endings gallery. |
| 6 Chapters 2 to 5 | Done | All five chapters and seven endings. Playthrough bot: 1000 random runs never get stuck; a careful first-time player is rescued in about 53% of runs. |
| 7 Meta and monetisation | Done with stand-ins | Tokens, supply shop, wait before chapters 3 to 5 (time, ad or tokens), retry a minigame for an ad, age and consent questions, sharing, real AdMob ads, play-data events, offline behaviour. Purchases, analytics and notifications are stand-ins behind interfaces (see below). |
| 8 Polish and QA | Done in the Editor | Save and profile survive a kill mid-write and a damaged file, save on app pause, text size, easy minigames, skip after repeated fails, screen-effects switch, letters on match-3 tiles, translation tables. 81 EditMode tests pass. A full game played through the real buttons in Play mode with no errors. Android APK builds. Not run on a phone. |
| 9 Release | Needs the owner | Store accounts, listings, soft launch. |

## How to play it

- In the Editor: open `Assets/Game/Scenes/Game.unity` and press Play. Use a portrait Game view (1080x1920).
- On an Android phone: install `Builds/Android/SevenDawns.apk` (a development build, made with
  `Seven Dawns > Build Android APK (development)`). The Builds folder is not in git.
- The DEBUG button (development builds and the Editor only) jumps between nodes and edits the state.
  Minigames in development builds have SKIP buttons.

## Editor menu: Seven Dawns

| Item | Does |
|---|---|
| Check Story Data | Validates every chapter, the events, the endings and the shop |
| Refresh Art | Rebuilds the list of pictures from `Assets/Art` (happens by itself when art changes) |
| Play 1000 Runs By Bot | Prints which endings a random player and a careful player reach, and how often |
| Delete Save And Profile | Back to a fresh install |
| Build Android APK | Development or release build to `Builds/Android/` |
| Write Translation Template | Lists the interface text in `Resources/Text/ui_template.csv` |

## Needs the owner

Nothing below blocks playing the game. Each item is a stand-in that works until the real thing exists.

| What | Where it plugs in |
|---|---|
| The art still missing (see `ART_MISSING.md`) | Drop files named by id anywhere into `Assets/Art/` |
| Music, sound effects, voice | Drop files named by id into `Assets/Game/Resources/Audio/` |
| Android ad ids | AdMob is in (`Scripts/Game/Services/AdMobAds.cs`). The iPhone ids are real. Android has none yet and uses Google's test ads: put the two ad unit ids in `AdMobAds.cs` and the app id in `Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings` |
| AdMob website | Under Privacy & messaging, publish the European consent message and the iPhone tracking message. The game shows them by itself. Without the first, players in Europe may get no ads |
| App Store number | `AppStoreId` in `Scripts/Game/Share.cs`. Until then the iPhone share message has no link. The Android link works once the game is on Google Play |
| iPhone bundle id | Set to `com.lasthaven.game`, the same as Android. It must match the app registered in AdMob and App Store Connect |
| Store products and the purchasing SDK | Implement `IStoreService` (stand-in: `StubStore.cs`). Product ids and prices are in `Economy.cs`; real prices come from the store |
| Analytics SDK | Implement `IAnalyticsService`. Events are sent only after the player allows it |
| Phone notifications ("Chapter 3 is ready") | Implement `INotificationService` with the Mobile Notifications package |
| Privacy policy and the wording of the age and consent questions | `Screens.Age` and `Screens.Consent`. Have it checked against the rules of the countries you release in |
| Package name, signing key, app icon | Player Settings. The package name is `com.lasthaven.game` and can never change once the game is in a store. The app is named "Last Haven"; the project, code and Editor menu keep the old working title, Seven Dawns |
| A run on real phones | Touch feel of the minigames, notches and safe areas, performance on a low-end phone, sound levels |
| Playtests | Whether the story reads well, whether first-time players are rescued about half the time, whether the wait before a chapter is acceptable |
| Translations | Fill in a copy of `ui_template.csv` and translated copies of the story files. A language picker in the settings is not built |
| Store listing, screenshots, age rating, soft launch | Phase 9 |

## Known limits

- Text that the code builds from several pieces is not all in the translation template.
- The release APK build has not been tried; it needs a signing key.
- iOS has not been built. Its scripts compile; the share sheet (`Assets/Plugins/iOS/ShareSheet.mm`) can only be compiled on a Mac.
- Development builds always show Google's test ads, on both systems. Real ads appear only in release builds.
- AdMob needs Android 7 (API 24) or newer.
- The minigames were checked in the Editor with a mouse and by script, not by touch.
