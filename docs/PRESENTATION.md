# Dead Frequency — presentation outline (CMD3833)

Target length: ~12 minutes + live demo + Q&A. One idea per slide; numbers come from our own test runs.

---

## 1. Title (20 s)
**Dead Frequency** — co-op top-down zombie survival for 1–4 players. Unity 6.3, Netcode for GameObjects 2.14.
*Say:* "Survive the horde, scavenge parts, and send a radio signal so the helicopter can find you."

## 2. The brief, mapped to our theme (1 min)
| Kitchen Chaos brief | Dead Frequency |
|---|---|
| Ingredients & spawners | Fuel cans, batteries, circuit boards, medicine (pooled item spawners in 6 zones) |
| Cutting counter | Workbench: hold to craft scrap metal → antenna, gunpowder → ammo box |
| Recipes & delivery counter | Order board: radio tower, generator, med tent, armory need specific combinations |
| Win / lose | 3 radio signals call the evac; reach the helipad in time — or get overrun |
*Say:* the brief's systems, but in a survivor-like (auto-firing weapons, level-up cards, waves).

## 3. Gameplay loop (45 s)
Survive (auto-fire, dash, XP orbs → team level-ups → upgrade cards) → Scavenge → Deliver/craft → Signal ×3 → Evac.
Side orders give rewards (turrets, team heal, free upgrade) or trigger a horde if they expire. Revive downed teammates.
*Show:* 10-second gameplay clip or screenshot.

## 4. Architecture: Model–View–Controller (1 min)
- **Model:** plain data and ScriptableObject definitions (weapons, zombies, items, recipes) in a `GameDatabase`.
- **Controller:** server-authoritative `NetworkBehaviour`s (flow, waves, combat, orders, interaction).
- **View:** visuals/audio only read replicated state (zombie models, combat FX, HUD).
- Everything (scenes, prefabs, UI) is generated from code by editor builders → reproducible, diff-able in git.

## 5. Server authority (1 min)
- Clients send **inputs and requests only**; the server validates everything (range checks, recipes, damage, XP).
- Zombies: NavMesh AI runs on the server only; clients get compressed transforms (half precision, XZ + yaw).
- Weapons fire on the server with registry-based targeting; cosmetic events are batched per tick into one unreliable message.
- Connection approval checks version, capacity (4) and match-in-progress.

## 6. Client-side prediction & reconciliation (1.5 min) ⭐
- Inputs quantised (~8 bytes/frame), sent unreliably with 3-frame redundancy.
- The client runs the **same deterministic motor** as the server, then reconciles against server state and replays unacknowledged inputs (determinism unit test on `feature/android`).
- Remote players are interpolated 100 ms in the past.
- **Result:** 160 ms RTT, ±10 ms jitter, 2 % packet loss (Multiplayer Tools Network Simulator) → **0 reconciliation corrections**. Also 0 corrections over a real Unity Relay connection (132 ms, Android branch).
*Demo hook:* F2 toggles prediction off to show the delay it hides.

## 7. Technical challenge: predicted pickups with rollback (1.5 min) ⭐
**Problem:** with 150 ms RTT, pressing *pick up* and waiting for the server feels broken.
**Solution:** the owner predicts the pickup instantly (item appears in hands, world item hides locally), tagged with a sequence number. The server re-checks range (with tolerance) and replies with a sequenced result; on rejection the client rolls back (item reappears, hands empty, reason shown).
**Evidence:** automated test requests a pickup 50 m away → predicted instantly → server answers *TooFar* → rolled back cleanly; two players racing for one item: loser sees "Too slow — someone else got it!".

## 8. Network object pooling & bandwidth (45 s)
- `INetworkPrefabInstanceHandler` pools for zombies (120), XP orbs (100), world items (30).
- Drone positions computed from server time (0 bytes); XP orbs have no transform sync; timers replicate one end timestamp.
- Combat batches size-capped to fit a single packet.

## 9. Connection lifecycle (1 min)
- 10 s connect timeout, readable disconnect reasons, clean return to menu.
- **Reconnect** within 90 s restores HP, weapons, upgrades, carried item and position (per-process token → `PlayerSession`).
- Host-only "return to lobby"; dedicated server auto-returns after a match.

## 10. Dedicated server (1 min)
- Headless build (`-batchmode -nographics -server`), 60 fps cap (2× tick), status log every 15 s.
- **Bug story:** the headless server froze right after loading the lobby — cameras were still trying to render without a GPU. Fix: the server disables cameras/listeners in every scene. Verified with 2 clients: full match, 0 exceptions.

## 11. Testing approach (45 s)
- Bot harness: `-bot -autoready -testobjectives` plays full matches, delivers orders, tests rejections, takes screenshots.
- Two standalone builds + headless server runs; latency simulation. Edit-mode unit tests (motor determinism, input quantisation, XP curve, name filter) live on `feature/android`.

## 12. Presentation & feel (30 s)
CC0 art (Quaternius, Kenney) fitted onto gameplay primitives (colliders/NavMesh unchanged), synthesized audio with adaptive music, hit flash, muzzle tracers, settings window, results screen with MVP.

## 13. Extension work (30 s, optional)
Android port on `feature/android`: touch controls via a virtual gamepad, Unity Relay join codes for internet play, solo mode with real pause, phone quality profile.

## 14. Reflection (30 s)
- What worked: server authority + prediction kept the game fair and responsive.
- Next: real-device playtests, host migration, more content.

---

## Live demo script (3 min)
1. Start **dedicated server** (`StartServer.bat`) — show the console status line.
2. Two clients join → lobby → pick characters → ready → countdown.
3. Show movement (F1 overlay: RTT, corrections), toggle **F2** to show prediction off/on.
4. Pick up a fuel can, deliver a wrong item (rejection toast), deliver correct parts → signal sent.
5. Close one client mid-match → rejoin with **RECONNECT** → same weapons and HP.
6. Show results screen (or `-matchtime 60` for a quick finish).

**Backup:** recorded video of the same steps in case the network misbehaves.
