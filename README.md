# Lunaria

<strong>Lunaria</strong> is a work-in-progress server emulator for a certain anime game.
The `SdkServer`, `GameServer`, and `QueryGateway` run as three .NET 10 processes.

[Discord](https://discord.gg/BE7CwcesZp)

## Warning

Lunaria is completely free and open source.
If anyone sold you this server or charged money to provide it, that was a scam.
Request a refund immediately and report the seller with any relevant proof.

## Overview

- `SdkServer`
  - HTTP APIs for signup, login, queue status, and hot-update manifests
  - SDK v3 request encryption (P-256 and AES-GCM)
  - Argon2id password hashing, per-account rate limiting, hour-long session tokens
  - Postgres with automatic SQLite fallback, so a single machine works out of the box
- `GameServer`
  - TCP + UDP game connections over SilverNet v2 (X25519 and AES-GCM)
  - Gameplay systems and SQLite (WAL) save persistence via EF Core migrations
- `QueryGateway`
  - Instance registry: game servers register, heartbeat, and get allocated round-robin
- `assets/`
  - gameplay table dumps plus banner and gameplay-policy configs, included, so the server runs without external data

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (10.0.400 or newer)

## Running

1. Restore dependencies and build.
```powershell
dotnet build -c Release
```
2. Start the three processes, in this order.
```powershell
dotnet run -c Release --project Source/Lunaria.QueryGateway
dotnet run -c Release --project Source/Lunaria.SdkServer
dotnet run -c Release --project Source/Lunaria.GameServer
```
3. Point the client at the server (see below).
4. Create the account through the sdk.
5. Enjoy.

### Connecting with the client

For the 1.0 client, export the SDK public key:

```powershell
dotnet run --project Source/Lunaria.SdkServer -- --export-sdk-key
```

Copy `Source/Lunaria.SdkServer/sdk-keys/seele_sdk_public_key.txt` beside
`seele.dll`, then load the patcher with the client. Keep `sdk-keys/sdk-private.pem`
on the server, including when moving it.

```bash
LUNARIA_GameServer__Port=30000
LUNARIA_GameServer__AssetsDir=/srv/lun/assets
LUNARIA_SdkServer__Database__PostgresUrl=postgres://user:pass@db:5432/lun
```

All options are validated at startup.

Configure server-disabled UI systems in `assets/gameplay-policy.json` under `disabledSystems`, using names from
[SystemFunction.cs](Game/Lunaria.Game.Resources/SystemFunction.cs). The default is empty. Restart the server to apply changes.

Redemption codes live in `assets/redeem-codes.json`: a `code`, its `rewards`, and an optional `expiresAt` date such as
`2027-01-31T23:59:00+08:00`. Each character can redeem a code once and receives the rewards by mail.
An optional `mail` replaces the default mail text.

Automatic mails live in `assets/system-mails.json`. Every character receives each entry once, from its `sendAt` date and
once the `unlockedBy` system is open. `expirationDays` counts from the delivery; leave it out for a mail that never expires.
Mails leave in date order, so a locked entry also holds back the later ones.
Never change the `id` of a mail that was already sent, or characters receive it again.

## Feature List

Checked entries have server implementations. Unchecked entries list remaining work.

* [x] SDK signup, login, sessions and queue; SilverNet v2 transport
* [x] Character growth, vitals, skills, constellations and talents
* [x] Deployment and temporary teams, including liquid pools
* [x] Inventory, currencies, item use, cooldowns, expiry and overflow handling
* [x] Consumable effects
* [ ] Special stamina buffs (**pending attribute mappings**)
* [x] Motive growth, break, refine, equipment and skins
* [x] Equipment growth, wear, locking, refinement and enchantment
* [x] Mail delivery, claims, expiry and questionnaire status
* [x] Main quest progression, daily missions and achievements
* [x] Cases: clues, evidence, deductions, publishing and reward claims
* [x] Activity catalog and sign-in calendars with bulk reward claims
* [x] Silver creature roster, battle selection and institute progression
* [x] Guides, rookie guides, global unlocks and red points
* [x] Notices and save persistence
* [x] Role creation, selection, login, naming and role information
* [x] Profiles, cosmetics and character showcases with friends-only visibility
* [x] Client settings and custom preferences
* [ ] Remaining account APIs, language and snapshots
* [x] Server disabled-system list
* [x] Character guidebook and guiding character
* [ ] Character break rewards and skins
* [ ] Character override activation and effects
* [x] Task tracking
* [x] Task acceptance and conditions
* [x] Task activation, reset, local variables and case clue-stage advancement
* [x] Battle entry, settlement and attributes
* [x] Battle data APIs, report ingestion, blackboards and attribute details
* [ ] Encoded battle rows, combat-rule verification and remaining battle progress events
* [x] World progression, gathering rewards, caps and region rewards
* [ ] Remaining collection unlock conditions and pickup effects
* [x] Wind roads and paid regional unlocks
* [ ] Additional map, NPC and region APIs
* [ ] Patrol monster transforms
* [x] NPC exposure pools and daily line and region limits
* [x] Gacha banners, pity, rebates and selectable rewards
* [x] Shops and month cards, including stock resets and daily login rewards
* [x] Local bind-diamond checkout and charge debt status
* [ ] Real-money payments
* [ ] Month-card item activation and reminder mails
* [ ] Stores and cumulative sign-in gifts
* [x] Wanted and Scarlet Gambit battle passes
* [x] Big month card and combined month-card rewards
* [x] Wanted runs, Catalysts, Memento effects, shops and weekly rewards
* [x] Wanted gems, talents, credit and NPC interactions
* [x] Wanted reward preselection and saved choices
* [ ] Native payouts for all Wanted reward choices
* [x] Dungeons, reward selection and claims, replays, limits and horde scores
* [x] Dungeon sweeping and weekly allowances
* [x] Abyss rooms, teams, stars, rewards and saved progress
* [ ] Native challenge stages and rewards
* [x] Hunt boards and investigations
* [x] House discovery, purchases, upgrades, income, XP and targets
* [x] Housing dispatch, expeditions and rewards
* [x] Intel production, upgrades, claims and risk regeneration
* [x] Butler services, effects and periodic rewards
* [x] Furniture inventory, editing and saved placements
* [x] Interior tasks, chapter milestones and furniture interactions
* [x] Favorite activities and text-mask records
* [x] Newspapers and one-time rewards
* [x] Affinity gifts, level rewards, visits, interactions and memoirs
* [x] Affinity Rambles, dates and Letters
* [x] Activity Trust from battles, dungeons, cases and property dispatch
* [x] Newbie journeys, task activities and Abyss objectives
* [x] Blind boxes and multi-reward activities
* [x] Compendium acquisition history, books, NPC gossip and claim handling
* [ ] Native Compendium reward tiers
* [x] Urban Memories, observations, submissions and core tracking
* [x] World skill trees and player level rewards
* [x] Crafting, material selection and recipe tokens
* [ ] Remaining crafting recipe unlock sources
* [x] Item decomposition and bulk exchanges
* [x] Horse racing, podium rewards and replay claims
* [x] Coffee stages, ingredients and reward claims
* [x] Scarlet Gambit runs, shops, snapshots and nightmare continuation
* [x] Lock picking pins, durability, recovery and skill points
* [ ] Native lock picking action XP payouts
* [ ] Other card games
* [x] Vehicles, horse skins and butler riding modifiers
* [x] Friends, search, recommendations, remarks and chat
* [ ] Platform social sync
* [x] Follow rewards
* [x] Puzzle and interaction records
* [ ] Redeem codes and remaining reward APIs
* [ ] GM commands and marquee notifications

## Legal Disclaimer

- Lunaria was developed for educational and research purposes.
- All trademarks, copyrights, and other intellectual property related to the original game
  belong to their respective owners.
- Use this software at your own risk. The authors assume no responsibility for any damages
  or legal consequences resulting from its use.

## License

AGPL3.0
