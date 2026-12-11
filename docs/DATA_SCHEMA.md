# Data schema

**Dead Frequency does not use a database.** There are no accounts, no online save data and no backend
storage: each match lives in the server's memory and ends when the match ends. The submission asks for a
"database schema", so this document describes the game's data model instead: the static game data, the
state replicated over the network, the server-only session store, and the few settings saved on the device.

```mermaid
erDiagram
    GameDatabase ||--o{ WeaponDefinition : Weapons
    GameDatabase ||--o{ PassiveDefinition : Passives
    GameDatabase ||--o{ ZombieDefinition : Zombies
    GameDatabase ||--o{ ItemDefinition : Items
    GameDatabase ||--o{ RecipeDefinition : Recipes
    RecipeDefinition }o--o{ ItemDefinition : "Items (up to 4)"
    ItemDefinition |o--o| ItemDefinition : "ProcessesInto (workbench)"
    OrderState }o--|| RecipeDefinition : "Recipe index"
    PlayerSession ||--o| Player : "restores on reconnect"
    Player ||--o{ WeaponSlot : Loadout
    Player ||--o{ PassiveSlot : Loadout
```

## 1. Static game data (Model, ScriptableObjects)

Authored in the editor, read-only at runtime, identical on server and clients. Only small ids (bytes)
go over the network; both sides look the rest up in `GameDatabase`.

| Table (asset) | Key | Fields |
|---|---|---|
| `GameDatabase` | — | `Weapons[]`, `Passives[]`, `Zombies[]`, `Items[]`, `Recipes[]` |
| `ItemDefinition` | `ItemId` (byte) | `DisplayName`, `Color`, `IsHeavy`, `ProcessesInto` (ItemId), `ProcessSeconds` |
| `RecipeDefinition` | index (byte) | `Station` (StationType), `OrderName`, `RewardText`, `Items[]` (ItemId, max 4) |
| `WeaponDefinition` | `WeaponId` (byte) | `DisplayName`, `Kind`, `Damage`, `DamagePerLevel`, `Cooldown`, `CooldownPerLevel`, `Range`, `Count`, `CountEveryLevels`, `Pierce`, `ArcDegrees`, `Knockback` (max level 5) |
| `PassiveDefinition` | `PassiveId` (byte) | `DisplayName`, `Description`, `ValuePerLevel` (max level 5) |
| `ZombieDefinition` | `ZombieType` (byte) | `DisplayName`, `MaxHealth`, `MoveSpeed`, `ContactDamage`, `AttackCooldown`, `Radius`, `Scale`, `Xp` |

## 2. Replicated state (server writes, clients read)

**NetworkVariables** hold state a late joiner must see. **NetworkLists** hold small collections.
All are written only by the server.

| Owner | Replicated fields |
|---|---|
| `GameFlowController` | `State`, `StateEndsAt` (one timestamp per timer), `MatchLength`, `Result`, `EndReason`, `SurvivedSeconds`, `EvacCalled` |
| `LobbyController` | `NetworkList<LobbyPlayerState>` (name, character, colour, ready), `AutoStartAt` |
| `OrderManager` | `NetworkList<OrderState>` (station, recipe, `FilledMask` bit per slot, `ExpiresAt`), `Signals`, `TurretsUntil` |
| `Workbench` | `Contents` (ItemId), `Progress` (byte) |
| `WorldItem` | `Item` (ItemId) |
| `TeamProgression` | `Xp`, `Level` |
| `ZombieController` | `Type`; position and yaw in a compressed custom transform (half precision, XZ + yaw) |
| `XpOrb` | `Value` |
| Player: `PlayerIdentity` | `DisplayName`, `ColorIndex`, `Character` |
| Player: `PlayerHealth` | `Health`, `MaxHealth`, `Life` (alive/downed/dead), `BleedOutAt`, `ReviveProgress` |
| Player: `PlayerInteractor` | `Held` (ItemId) |
| Player: `PlayerLoadout` | `NetworkList<WeaponSlot>`, `NetworkList<PassiveSlot>`, `PendingUpgrades` |
| Player: `PlayerStats` | `Kills`, `Damage` |

**Messages (RPCs)** carry events instead of state:

| Struct | Direction | Purpose |
|---|---|---|
| `PlayerInputFrame` / `InputBatch` | client → server, unreliable | Quantised input (~8 bytes per frame), last 3 frames resent for loss tolerance |
| `PlayerNetState` | server → clients, unreliable | Authoritative motor state: the owner reconciles with it, everyone else interpolates |
| Interaction request / result | client ↔ server | Sequenced pickup/deliver/drop requests and the server's verdict (prediction rollback) |
| `UpgradeOfferSet` / `UpgradeOffer` | server → one client | The upgrade cards offered after a level-up |
| `CombatBatch` (`ShotEvent`, `HitEvent`) | server → all, unreliable | One batch per tick of cosmetic combat events |
| Toast (`ToastType` + byte) | server → all | HUD messages as an enum instead of strings |

## 3. Server-only session store

`PlayerSessionRegistry` keeps one `PlayerSession` per connection token, in server memory only, so a player
who drops can reconnect within 90 seconds and get their state back.

| Field | Meaning |
|---|---|
| `Token` | Random per-process token the client sends when connecting (the key) |
| `ClientId`, `IsConnected`, `DisconnectedAt` | Current NGO client id and connection status |
| `PlayerName`, `ColorIndex`, `Character` | Lobby choices |
| `HasSpawnedInMatch`, `HasSavedState` | Whether there is state to restore |
| `LastPosition`, `Health`, `MaxHealth`, `LifeState`, `PendingUpgrades`, `HeldItem`, `Kills`, `DamageDealt` | Snapshot restored on reconnect |
| `Weapons` (list of `WeaponSlot`), `Passives` (list of `PassiveSlot`) | Loadout restored on reconnect |

## 4. Saved on the device (PlayerPrefs)

| Key | Value |
|---|---|
| `df.name`, `df.address`, `df.port` | Last survivor name, server address and port typed in the menu |
| `df_master_volume`, `df_music_volume`, `df_sfx_volume` | Volume sliders (0–1) |
| `df_screen_shake`, `df_fullscreen` | Display settings |
