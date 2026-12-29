# Dead Frequency — presentation (CMD3833)

**Time limit: 5–7 minutes including the live demo.** Plan: 6:50. The rubric asks for four things, marked ①–④ below:
① theme and concept, ② a demo with at least two players connected, ③ one networking challenge and how it was solved,
④ polished features (sound, VFX, UI).

Slides: `docs/Dead_Frequency_Presentation.pptx` (8 slides). Before starting, have the demo running:
`tools\DemoRun.ps1 -MatchSeconds 150` (dedicated server + two clients in the lobby), see `docs/DEMO_CHECKLIST.md`.

| # | Slide | Time | Running total |
|---|---|---|---|
| 1 | Title | 0:20 | 0:20 |
| 2 | Theme & concept ① | 0:45 | 1:05 |
| 3 | How it maps to the brief | 0:35 | 1:40 |
| 4 | Live demo ② ④ (switch to the game) | 2:50 | 4:30 |
| 5 | Networking challenge: predicted pickups ③ | 1:00 | 5:30 |
| 6 | Architecture & server authority | 0:40 | 6:10 |
| 7 | Released on itch.io | 0:20 | 6:30 |
| 8 | Summary & thanks | 0:20 | 6:50 |

---

## 1. Title (0:20)
**Dead Frequency** — co-op zombie survival for 1–4 players. Unity 6.3, Netcode for GameObjects.
*Say:* "The town has fallen, and the military will only answer a working radio. You and your friends have to
survive the horde long enough to build one."

## 2. Theme & concept ① (0:45)
- Top-down co-op survival: weapons fire automatically, so players focus on moving, scavenging and teamwork.
- Scavenge parts (fuel, batteries, circuit boards, medicine) from the gas station and stores.
- Deliver the right parts to camp stations: radio tower, generator, medical tent, armory.
- Three radio signals call the helicopter; reach the helipad before time runs out. If everyone goes down, you lose.

## 3. How it maps to the brief (0:35)
| Brief | Dead Frequency |
|---|---|
| Ingredients & spawners | Scavenged parts from pooled spawners in six zones |
| Cutting counter | Workbench: hold to craft scrap → antenna, gunpowder → ammo |
| Recipes & delivery counter | Stations that accept specific part combinations |
| Win / lose | Evacuate after three signals, or get overrun / run out of time |

## 4. Live demo ② ④ (2:50) — switch to the game windows
Two clients are already in the lobby; the dedicated server window shows its status line.
1. **(0:20) Connection.** Point at the server window: "Dedicated server, two clients connected." Mention the main
   menu has Host, Client and Server buttons. Both players press READY → synced **countdown**.
2. **(0:40) Movement & sync.** Move both players; animations match on both screens. Press **F1** (network overlay:
   RTT, corrections).
3. **(0:50) Interaction.** Pick up a part (sparkle + sound + held item), deliver a *wrong* part (rejected toast),
   then the right one (slot lights up with a flash). Finish an order → **order complete** burst, sound, toast.
4. **(0:30) Prediction.** Press **F2** to turn prediction off: movement now lags by the round trip. Turn it back on.
5. **(0:30) Game flow.** The **timer** runs out (or everyone goes down) → the **results screen** appears on both
   clients at once, with time survived, kills and each player's status.

*If anything fails: play the backup video and keep talking over it.*

## 5. Networking challenge: predicted pickups ③ (1:00)
**Problem:** picking up is server-authoritative, so with ~150 ms ping, pressing the key and waiting for the server
felt broken — and if the client simply took the item, two players could both "have" the same one.
**Solution:**
- The client **predicts** the pickup instantly (item in hands, world item hidden locally) and tags the request
  with a sequence number.
- The **server re-checks** everything (range with a small tolerance, item still free, hands empty) and replies.
- On rejection the client **rolls back**: the item reappears, the hands empty, and the reason is shown.
**Evidence:** an automated test asks for an item 50 m away → predicted instantly → server answers *TooFar* →
rolled back cleanly. Two players racing for one item: the loser sees "Too slow — someone else got it!".

## 6. Architecture & server authority (0:40)
- **MVC:** Model = data & definitions; Controller = server-authoritative NetworkBehaviours; View = visuals and audio only.
- **Server decides everything:** spawning, recipe validation, damage, XP, scoring. Clients send inputs and requests.
- **Movement:** client prediction + reconciliation with a deterministic motor. At 160 ms ping and 2 % packet loss:
  0 corrections.
- **Bandwidth:** RPCs for events, NetworkVariables for state, timers replicate one end time, pooled network objects,
  combat events batched per tick.
- **Connections:** timeouts, readable disconnect reasons, reconnect within 90 s restores the player, dedicated server build.

## 7. Released on itch.io (0:20)
<https://denis-tang.itch.io/dead-frequency> (QR code on the slide)
*Say:* "After the assignment scope I ported the game to Android and published it on itch.io. It plays offline, or online
with a 6-letter room code, and I tested it on a real tablet."
*Running late? Skip this slide: just point at the QR code.*

## 8. Summary & thanks (0:20)
"Dead Frequency covers the whole brief — networked interactables, spawners with pooling, recipe stations,
server authority, prediction, and a synced game flow — in an original theme. Thank you. Questions?"

---

## Q&A preparation (5 marks)

**Why RPCs for some things and NetworkVariables for others?**
NetworkVariables hold *state* a late joiner must see (health, held item, order list, match state). RPCs carry one-off
*events* (pickup request, toast, combat effects). Combat effects go in one unreliable batch per tick, because a lost
effect doesn't matter.

**How does client-side prediction work?**
The client applies its input immediately using the same deterministic motor as the server, keeps the inputs the server
hasn't acknowledged, and when a server state arrives it resets to it and replays those inputs. If prediction was right,
nothing visible changes.

**What stops a client from cheating?**
Clients only send inputs and requests. The server validates range, recipes and timing, and applies damage and scoring
itself, so a modified client can't give itself items or points.

**What happens if a player disconnects?**
Their session is kept for 90 s. If they rejoin, they get back their health, weapons, upgrades, held item and position.
Timeouts and server shutdown show a clear message and return to the menu.

**How did you test networking?**
A bot harness plays full matches automatically (deliveries, rejected pickups, screenshots), latency simulation
(160 ms, ±10 ms jitter, 2 % loss), a headless dedicated server run, and edit-mode unit tests (e.g. motor determinism).

**What would you improve next?**
Host migration, matchmaking, more maps. An Android port with Unity Relay join codes is already published at
<https://denis-tang.itch.io/dead-frequency> (source: `feature/android` branch).

**Why object pooling?**
Zombies, XP orbs and items spawn and despawn constantly; pooling through `INetworkPrefabInstanceHandler` avoids
instantiation spikes and garbage collection on every peer.
