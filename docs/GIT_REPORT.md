# Git report — Dead Frequency

Repository: <https://github.com/PAL-debuff/2D-Multiplayer-Game>  
Report for `main` generated on 2026-12-29 by `tools/git_report.py`.

## Summary

| | |
|---|---|
| Commits on `main` | 59 (50 changes + 9 merges) |
| First / last commit | 2026-11-27 / 2026-12-13 |
| Authors | PAL-debuff (59) |
| Commit types | feat 28, docs 8, test 4, other 3, chore 3, fix 3, tools 1 |

## Public release

The Android version is published on itch.io: <https://denis-tang.itch.io/dead-frequency>

| | |
|---|---|
| Version | 1.0.0, released 2026-12-29 (free, donations optional) |
| Download | `DeadFrequency-1.0.0.apk`, Android 8.0 or newer, 64-bit |
| Play modes | Solo offline, online rooms with a 6-letter code (Unity Relay), LAN |
| Source | `feature/android` branch |
| Tested | Signed build on a real tablet: solo, and an online match with a PC client |

![Public itch.io page of Dead Frequency](itch/store_page.png)

## Branching model

- `main` — the submitted version; updated by merging `develop`.
- `develop` — integration branch; every feature branch is merged here with `--no-ff`, so each feature stays visible as a unit.
- `feature/*` — one branch per milestone (project setup, combat core, supplies & delivery, dedicated server & audio, art pass, UI & settings).
- `feature/android` — extension work after the assignment scope (mobile port, Relay join codes), published on itch.io; the assignment itself is on `main`.

Commit messages follow *Conventional Commits* (`feat(scope): …`, `fix(scope): …`, `docs: …`, `test: …`).

Remote branches: `develop`, `feature/android`, `feature/android-release`, `feature/art-pass`, `feature/combat-core`, `feature/menu-commercial`, `feature/project-setup`, `feature/server-audio-polish`, `feature/supplies-delivery`, `feature/ui-commercial`, `feature/ui-settings-polish`, `main`

## Merges

| Date | Commit | Merge |
|---|---|---|
| 2026-11-27 | [`1e8b323`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/1e8b323) | merge: week 1 project setup, connection lifecycle and predicted movement |
| 2026-11-27 | [`6ecc817`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/6ecc817) | merge: week 2 zombies, weapons, upgrades and match results |
| 2026-11-27 | [`397448f`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/397448f) | merge: week 3 supplies, deliveries, revive and evac |
| 2026-11-27 | [`aa9d235`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/aa9d235) | merge: week 4 dedicated server, latency testing, audio and polish |
| 2026-11-28 | [`d4389f7`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/d4389f7) | merge: CC0 art pass (animated characters, dressed map) |
| 2026-11-28 | [`ccf4472`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/ccf4472) | merge: settings window, UI restyle, muzzle tracers and zombie scale |
| 2026-12-11 | [`7b0ca8d`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/7b0ca8d) | merge: weeks 1-4, art pass and UI polish for the CMD3833 submission |
| 2026-12-11 | [`f676bde`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/f676bde) | merge: unit tests, demo launcher and demo checklist |
| 2026-12-11 | [`a1328dc`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/a1328dc) | merge: pickup/delivery particles, presentation, slides and submission docs |

## Activity by week

| Week | Commits |
|---|---|
| 1 | 45 |
| 3 | 14 |

## All commits (oldest first)

| Date | Commit | Author | Message |
|---|---|---|---|
| 2026-11-27 | [`322367a`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/322367a) | PAL-debuff | Initial check-in |
| 2026-11-27 | [`b202ed4`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/b202ed4) | PAL-debuff | chore: sync editor-generated project settings |
| 2026-11-27 | [`95d015b`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/95d015b) | PAL-debuff | chore: convert project to 3D URP and install netcode packages |
| 2026-11-27 | [`a5dd732`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/a5dd732) | PAL-debuff | feat(core): add project constants, data models and assembly definition |
| 2026-11-27 | [`951b56e`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/951b56e) | PAL-debuff | feat(network): add connection lifecycle manager and scene director |
| 2026-11-27 | [`98f5eff`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/98f5eff) | PAL-debuff | feat(gameplay): add lobby, match flow and predicted player movement |
| 2026-11-27 | [`25d69d8`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/25d69d8) | PAL-debuff | feat(ui): add main menu, lobby, HUD and player visuals at 1080p |
| 2026-11-27 | [`33ea9ab`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/33ea9ab) | PAL-debuff | feat(editor): generate prefabs, scenes and placeholder map from code |
| 2026-11-27 | [`8cb8d27`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/8cb8d27) | PAL-debuff | chore: configure build scenes, player settings and add README |
| 2026-11-27 | [`0c41816`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/0c41816) | PAL-debuff | test: add dev launch flags and automated two-instance test harness |
| 2026-11-27 | [`1e8b323`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/1e8b323) | PAL-debuff | merge: week 1 project setup, connection lifecycle and predicted movement |
| 2026-11-27 | [`269b14c`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/269b14c) | PAL-debuff | feat(data): add ScriptableObject definitions for weapons, items and zombies |
| 2026-11-27 | [`5d622ef`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/5d622ef) | PAL-debuff | feat(network): add network object pool via prefab instance handlers |
| 2026-11-27 | [`a0d5e6a`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/a0d5e6a) | PAL-debuff | feat(combat): add server-side zombies, waves, weapons and team XP |
| 2026-11-27 | [`21f032d`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/21f032d) | PAL-debuff | feat(player): add health, downed state, loadout upgrades and match results |
| 2026-11-27 | [`c23d57e`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/c23d57e) | PAL-debuff | feat(ui): add combat effects, drones, player HUD and results screen |
| 2026-11-27 | [`eae232e`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/eae232e) | PAL-debuff | feat(editor): generate zombie and XP prefabs, pools and baked NavMesh |
| 2026-11-27 | [`b38a40a`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/b38a40a) | PAL-debuff | test: let bots pick characters and upgrades and log combat state |
| 2026-11-27 | [`6ecc817`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/6ecc817) | PAL-debuff | merge: week 2 zombies, weapons, upgrades and match results |
| 2026-11-27 | [`b2d8b93`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/b2d8b93) | PAL-debuff | feat(data): add item and recipe definitions for supply deliveries |
| 2026-11-27 | [`e34b8d4`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/e34b8d4) | PAL-debuff | feat(interaction): add server-validated interactions with predicted pickups |
| 2026-11-27 | [`a461a54`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/a461a54) | PAL-debuff | feat(interaction): add pooled world items, item spawners, workbench and dumpster |
| 2026-11-27 | [`319f2ff`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/319f2ff) | PAL-debuff | feat(orders): add delivery stations, timed orders and rewards |
| 2026-11-27 | [`b6ff391`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/b6ff391) | PAL-debuff | feat(flow): add reviving, radio evac and win/lose reasons |
| 2026-11-27 | [`ba5b2b1`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/ba5b2b1) | PAL-debuff | feat(ui): add order board, prompts, toasts, held items and station labels |
| 2026-11-27 | [`61422c1`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/61422c1) | PAL-debuff | feat(editor): place stations, spawners, turrets and helipad in the Game scene |
| 2026-11-27 | [`a49f86f`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/a49f86f) | PAL-debuff | test: add objective, god-mode and rejected-pickup checks to bot harness |
| 2026-11-27 | [`397448f`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/397448f) | PAL-debuff | merge: week 3 supplies, deliveries, revive and evac |
| 2026-11-27 | [`c366790`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/c366790) | PAL-debuff | feat(build): add client and dedicated server build menu |
| 2026-11-27 | [`d09b89f`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/d09b89f) | PAL-debuff | fix(server): run headless without rendering, cap frame rate, log status |
| 2026-11-27 | [`c92abe5`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/c92abe5) | PAL-debuff | feat(audio): add synthesized sound effects and adaptive music |
| 2026-11-27 | [`d75fde8`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/d75fde8) | PAL-debuff | feat(fx): add hurt vignette, station bursts and client turret aiming |
| 2026-11-27 | [`abeabab`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/abeabab) | PAL-debuff | docs: document builds, launch flags, audio and the asset list |
| 2026-11-27 | [`aa9d235`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/aa9d235) | PAL-debuff | merge: week 4 dedicated server, latency testing, audio and polish |
| 2026-11-27 | [`86bb986`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/86bb986) | PAL-debuff | feat(art): import CC0 Quaternius and Kenney models with an art pipeline |
| 2026-11-27 | [`383b046`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/383b046) | PAL-debuff | feat(view): animated survivor and zombie models |
| 2026-11-27 | [`87aa620`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/87aa620) | PAL-debuff | feat(map): dress Halden Crossing with vehicles, buildings and props |
| 2026-11-27 | [`5fde379`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/5fde379) | PAL-debuff | docs: describe the art pipeline |
| 2026-11-28 | [`d4389f7`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/d4389f7) | PAL-debuff | merge: CC0 art pass (animated characters, dressed map) |
| 2026-11-28 | [`36ce176`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/36ce176) | PAL-debuff | fix(view): shots leave the weapon muzzle; zombies sized to read like survivors |
| 2026-11-28 | [`b31ca1f`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/b31ca1f) | PAL-debuff | feat(ui): settings window from the main menu and the Esc menu |
| 2026-11-28 | [`9557840`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/9557840) | PAL-debuff | feat(ui): restyled UI kit, 3D main menu and a new results screen |
| 2026-11-28 | [`b9756f1`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/b9756f1) | PAL-debuff | test: capture menu, settings and results screenshots in bot runs |
| 2026-11-28 | [`ccf4472`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/ccf4472) | PAL-debuff | merge: settings window, UI restyle, muzzle tracers and zombie scale |
| 2026-11-28 | [`68764ce`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/68764ce) | PAL-debuff | fix(view): zombie hit flash no longer depends on the emission keyword |
| 2026-12-11 | [`7ab7c9a`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/7ab7c9a) | PAL-debuff | docs: add presentation outline; rename Docs to docs |
| 2026-12-11 | [`d61d852`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/d61d852) | PAL-debuff | docs: fix asset list link after the folder rename |
| 2026-12-11 | [`7b0ca8d`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/7b0ca8d) | PAL-debuff | merge: weeks 1-4, art pass and UI polish for the CMD3833 submission |
| 2026-12-11 | [`47ed078`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/47ed078) | PAL-debuff | test, tools: unit tests, demo launcher and demo checklist |
| 2026-12-11 | [`befce4d`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/befce4d) | PAL-debuff | tools: start the demo server without cmd and show its log in a viewer window |
| 2026-12-11 | [`f676bde`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/f676bde) | PAL-debuff | merge: unit tests, demo launcher and demo checklist |
| 2026-12-11 | [`d2c1359`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/d2c1359) | PAL-debuff | feat(fx): sparkle on item pickup and on each part delivered |
| 2026-12-11 | [`3ece95d`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/3ece95d) | PAL-debuff | docs: 7-minute presentation, slide deck, data schema, submission checklist, git report tool |
| 2026-12-11 | [`a1328dc`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/a1328dc) | PAL-debuff | merge: pickup/delivery particles, presentation, slides and submission docs |
| 2026-12-11 | [`0fb31f6`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/0fb31f6) | PAL-debuff | docs: git report for the submission |
| 2026-12-13 | [`1b89d75`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/1b89d75) | PAL-debuff | UI overhaul: commercial-style HUD, cards, menus and feedback |
| 2026-12-13 | [`1ac5ccf`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/1ac5ccf) | PAL-debuff | docs: refresh git report after the UI overhaul |
| 2026-12-13 | [`ab6b51e`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/ab6b51e) | PAL-debuff | docs: slide deck screenshots show the new UI |
| 2026-12-13 | [`0066136`](https://github.com/PAL-debuff/2D-Multiplayer-Game/commit/0066136) | PAL-debuff | feat(ui): commercial-style main menu |
