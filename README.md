# MMO Vertical Slice for Unity

A small but complete MMORPG slice: a server-authoritative world with client prediction, interest management, combat, chat and parties, backed by a Node.js account and character API. The same Unity build runs as a dedicated server, a player client or a headless bot.

![Party fighting wolves on a dedicated server](Docs/demo.gif)

The clip is a real session: a dedicated server process, ten headless bot clients and one windowed client, all talking over UDP on localhost, with accounts and characters served by the Node.js API.

## What is in the box

| Area | What it does |
| --- | --- |
| **Movement** | 30 Hz fixed-tick simulation shared by server and client. The client predicts its own movement, keeps unacknowledged inputs in a ring buffer and replays them when the server disagrees. |
| **Remote entities** | Snapshots every second tick, rendered 150 ms in the past with interpolation and capped extrapolation. |
| **Input validation** | The server simulates every move itself. Inputs pass a tick-order check and a token bucket, so a client that sends inputs faster than the tick rate gains nothing. |
| **Interest management** | Grid-based area of interest with hysteresis. Each client only receives the entities around it; everything else is hidden at the network level. |
| **Combat** | Targeting, auto attack and three cooldown abilities per class (Warrior, Mage). Range, line of sight, cooldown and mana are checked on the server. |
| **Mobs** | Server-side AI with wander, aggro, chase, attack, leash and respawn. Kills grant experience, levels and gold. |
| **Chat** | Say (zone-wide), whisper and party channels with length limits, sanitizing and a per-player rate limit. |
| **Parties** | Invite, accept, leave, kick and promote. Party frames, party chat and shared experience for members in range. |
| **Accounts** | Node.js + Express API: register and login (bcrypt + JWT), characters, one-time session tickets and server-only save routes. In-memory and MongoDB storage behind one interface. |
| **Run modes** | Offline host, dedicated server (`-server`), auto-connecting client and headless bots (`-bot`) from one build. |
| **Tooling** | Network Debugger window, in-game network overlay, simulated latency / jitter / loss, server ghost view and a one-click content builder. |
| **Tests** | 143 edit-mode tests, 9 play-mode tests in the real scene and 29 backend tests. |

## Try it

### Offline, in the editor

1. Open the project with **Unity 6000.3** (URP).
2. Open `Assets/MmoSlice/Demo/Scenes/World.unity` and press Play.
3. Pick a name and a class under **Play offline** and press **Host offline game**.

This hosts a local server inside the editor with an in-memory character store. No backend is needed.

![Login screen](Docs/login.png)

### Full stack on Windows

```
cd backend
npm install
npm start
```

The API listens on port 3000 and keeps data in memory unless `STORAGE=mongo` is set.

Build the player with **Tools > MMO Slice > Build > Windows Player**, then start a dedicated server, a few bots and a client:

```
Builds\Windows\MmoSlice.exe -batchmode -nographics -server -port 7777 -backend http://127.0.0.1:3000 -logFile server.log
Builds\Windows\MmoSlice.exe -batchmode -nographics -bot -botIndex 1 -port 7777 -backend http://127.0.0.1:3000 -logFile bot1.log
Builds\Windows\MmoSlice.exe -autoconnect -username alice -password alice-password -character Aria -class warrior
```

The last line registers the account and character if they do not exist yet and enters the world. Started without flags, the client shows the login screen, where the same steps are done by hand. All flags are listed in [Docs/dedicated-server.md](Docs/dedicated-server.md).

### Controls

| Input | Action |
| --- | --- |
| `WASD` / arrows | Move |
| `Tab` / left click | Select a target. Auto attack starts when it is in range. |
| `1` `2` `3` | Class abilities |
| `Esc` | Clear target |
| `Enter` | Chat. `/w name text` whispers, `/p text` talks to the party. |
| `/invite name` | Invite to party. Also `/accept`, `/decline`, `/leave`, `/kick name`, `/promote name`. |
| `F1` | Toggle the network overlay |
| `F2` | Cycle the simulated link: off, 80 ms with 10 ms jitter, 150 ms with 30 ms jitter and 5 % loss |
| `F3` | Show the server's position of your character as a ghost ring |

![Party, target frame and level up](Docs/mmo.png)

## Architecture

```mermaid
flowchart LR
    subgraph Client
        Input[PlayerController] --> Predictor[ClientPredictor]
        Predictor --> View[EntityView]
        Buffer[SnapshotBuffer] --> View
        Ui[GameUi]
    end

    subgraph GameServer[Game server]
        Validator[InputValidator] --> Sim[MovementSimulation]
        Sim --> Entities[NetEntity]
        Combat[CombatRules] --> Entities
        Brain[MobBrain] --> Entities
        Grid[InterestGrid] --> Entities
        Chat[ChatRules]
        Party[PartyManager]
    end

    subgraph Backend[Account API]
        Api[Express routes] --> Store[(Memory or MongoDB)]
    end

    Predictor -- inputs, unreliable --> Validator
    Entities -- state and ack --> Predictor
    Entities -- snapshots --> Buffer
    Ui -- chat and party commands --> Chat
    Ui -- login, characters, ticket --> Api
    GameServer -- validate ticket, save character --> Api
```

Rules live in plain C# classes (`MovementSimulation`, `ClientPredictor`, `InputValidator`, `SnapshotBuffer`, `InterestGrid`, `CombatRules`, `MobBrain`, `ChatRules`, `PartyManager`) with no dependency on the transport, so they run in edit-mode tests without a scene. `NetEntity`, `PlayerLink` and `GameServer` are the only classes that touch Netcode for GameObjects. Classes, abilities, mobs, the zone and all network tuning values are ScriptableObject assets.

### From login to spawn

```mermaid
sequenceDiagram
    participant C as Client
    participant A as Account API
    participant S as Game server

    C->>A: POST /auth/login
    A-->>C: JWT
    C->>A: GET /characters, POST /characters
    C->>A: POST /sessions (character id)
    A-->>C: one-time ticket, valid 60 s
    C->>S: connect, ticket as connection payload
    S->>A: POST /server/sessions/validate (X-Server-Secret)
    A-->>S: character data, ticket consumed
    S-->>C: approved, player spawned and shown to its owner
    S-->>C: nearby entities shown by the interest grid
    loop every 20 s, on level up and on disconnect
        S->>A: PUT /server/characters/:id/state
    end
```

The game server never sees a password or a JWT, and a client never talks to the save routes. A ticket works once, for one character, for one minute. The server also refuses a character that is already in the world.

### Prediction and reconciliation

```mermaid
sequenceDiagram
    participant C as Client
    participant S as Server

    Note over C: tick 100: sample input, simulate locally, store in ring buffer
    C->>S: inputs 98, 99, 100 (unreliable, last 3 resent)
    Note over C: ticks 101 to 104: keep predicting
    Note over S: validate, simulate one input per tick
    S-->>C: state after input 100 (position, ack = 100)
    Note over C: drop inputs up to 100, compare with what was predicted for 100
    alt within 1 cm
        Note over C: nothing to do
    else mismatch
        Note over C: rewind to the server state, replay inputs 101 to 104, blend the visual offset
    end
```

## Netcode decisions

- **One simulation, two callers.** `MovementSimulation.Step` is a pure function of state, input and static collision. The server calls it for every entity and the owning client calls it for its own character, so an honest client predicts exactly what the server will compute.
- **Inputs are unreliable and redundant.** Each packet carries the newest input plus the previous two. A lost packet usually costs nothing, and nothing ever waits on a resend.
- **The server acknowledges input ticks.** Every state message to the owner carries the last accepted input tick. The client replays only what the server has not processed yet, and corrections are blended over 120 ms unless they exceed 4 m.
- **Other entities are interpolated.** Remote players and mobs are drawn 150 ms in the past between two snapshots, with at most 200 ms of extrapolation when packets are late. Idle entities drop to a keep-alive rate.
- **The interest grid is the only authority on visibility.** Every networked object is spawned with no observers and is shown or hidden per client by the grid (10 m cells, 2 cells of view, 1 cell of hysteresis). The first multi-process test showed why: Netcode for GameObjects registers every existing player as an observer of a new player object regardless of the visibility callback, which left some neighbours marked visible on the server but never spawned on the client. A periodic audit now compares the grid with the transport's observer lists and counts repairs. It stayed at zero in every run after the change.
- **Custom link conditioner.** Latency, jitter and loss are simulated in the project's own send and receive paths, so they work in builds and in bots, not only in the editor.

## What the server refuses to trust

| Client says | Server does |
| --- | --- |
| "I am here now." | Nothing. Clients only send move directions. Positions come from the server simulation. |
| Inputs faster than the tick rate (speed hack) | Token bucket: one input credit per server tick, burst of 8. Extra inputs are counted and dropped, and the client is corrected. |
| Old or far-future input ticks | Stale ticks are ignored. Ticks too far ahead are rejected. |
| "Cast ability 2 on that target." | Checks caster alive, target exists and is hostile and alive, range plus a small tolerance, line of sight, cooldown and mana. Failures are reported back with a reason. |
| Damage, healing, experience, gold, loot | Never accepted from a client. All of it is computed on the server. |
| Chat text | Trimmed, control characters and angle brackets removed so no rich-text markup gets through, capped at 160 characters, rate limited per player. |
| Party commands | Only the leader can kick or promote. Invites expire, party size is capped. |
| Connection payload | Must be a ticket the API issued for that character. Oversized payloads are rejected before any HTTP call. |
| Calls on someone else's object | Every client-to-server RPC is owner-only. |

The API validates every body, limits the auth routes per IP, stores bcrypt hashes and keeps the save routes behind a shared server secret. Transport encryption is not set up in this slice.

## Measured

All numbers come from one Windows desktop (20 logical cores, 32 GB RAM) with every process on localhost: the API with in-memory storage, a dedicated server started with `-batchmode -nographics`, and one client process per bot. They show that the slice behaves, not how it scales across a real network.

**40 bots for 130 seconds.** Half of the bots ran with 80 ms latency, 15 ms jitter and 2 % loss in both directions.

| Metric | Result |
| --- | --- |
| Server tick cost | 1.1 to 1.8 ms average per 10 s window, 8.5 ms worst tick after start-up, against a 33.3 ms budget |
| Server process | 17 % of one core, 180 MB working set |
| Inputs | 153,200 accepted, 0 rejected for rate |
| Entities sent per client | 21 to 32 on average out of 44 to 49 in the world (the zone is small and the bots crowd three camps) |
| Input-to-ack delay | median 39 ms without simulated lag, 205 ms with it |
| Reconciliations | 0 across all 40 bots |
| Interest audit repairs | 0 |
| Errors in server or bot logs | 0 |

The API allows 30 auth requests per minute per IP. All bots share `127.0.0.1`, so this run used `AUTH_RATE_MAX=5000`.

**Speed hack.** A client was made to run its simulation at 90 ticks per second for 8 seconds while holding a direction.

| | Inputs sent | Speed measured on the server | Reconciliations |
| --- | --- | --- | --- |
| Honest client | 30 / s | 5.9 m/s | 0 |
| 3x speed hack | 90 / s | 5.9 m/s | 118 |

The server dropped 477 inputs for rate and the cheater moved at the normal speed.

**Bad link.** With 150 ms latency, 30 ms jitter and 5 % loss in both directions the client stayed responsive: input-to-ack delay was about 350 ms, 12 inputs were in flight, and the predicted character ran up to 3.2 m ahead of the server ghost and settled on it when it stopped. Input redundancy covered the loss, so there were no corrections. At 100 ms and 30 % loss, 3 corrections happened in 8 seconds.

![Predicted character ahead of the server ghost](Docs/prediction.png)

**Interest management.** In the 11 player session from the clip the windowed client received 3 to 10 entities at a time while the world held 16 to 26, and no combat event near any client came from an entity that client could not see.

Bandwidth was not measured.

## Provided but not verified

These are in the repository and were written with care, but have not been run:

- `backend/Dockerfile`, `server/Dockerfile` and `docker-compose.yml`. Docker was not running on the development machine.
- The MongoDB storage implementation (`backend/src/store/mongoStore.js`). The backend tests run against the in-memory store through the same interface.
- The Linux dedicated server build (**Tools > MMO Slice > Build > Linux Dedicated Server**). The Linux Dedicated Server module was not installed. The dedicated server was verified as a headless Windows player.

Known limits: one zone on one server process, no lag compensation for abilities beyond a range tolerance, no transport encryption, and visibility across several clients is verified by the multi-process runs above rather than by automated tests.

## Project layout

```
Assets/MmoSlice
├── Runtime
│   ├── Core          NetSettings asset, random source
│   ├── Simulation    Movement, prediction, input validation, snapshots, link conditioner
│   ├── Interest      Grid-based area of interest
│   ├── Combat        Abilities, classes, mobs, cast rules, mob AI, experience curve
│   ├── Chat          Parsing, sanitizing, rate limiting
│   ├── Party         Party and invite rules
│   ├── Persistence   Character store interface, local store, REST client
│   └── Net           NetEntity, PlayerLink, GameServer
├── Demo              World scene, UI Toolkit HUD and login, player controller, bot client, data assets
├── Editor            Demo content builder, Network Debugger, build menu
└── Tests             Edit-mode rule tests and play-mode host session tests

backend               Express API, storage implementations, tests, Dockerfile
server                Dockerfile for the Linux dedicated server
Docs                  Dedicated server guide and media
```

**Tools > MMO Slice > Rebuild Demo Content** regenerates every asset, prefab and the scene from code. **Tools > MMO Slice > Network Debugger** shows server and client counters, every entity with its observer count, the interest grid in the Scene view and sliders for the simulated link.

## Tests

| Suite | Count | Covers |
| --- | --- | --- |
| Edit mode | 143 | Movement and collision, prediction and replay, input validation, snapshot interpolation, interest grid, combat rules, mob AI, chat, parties, character store |
| Play mode | 9 | The real scene in host mode: spawning, movement speed, obstacles, killing a mob for experience and gold, rejected casts, chat sanitizing and rate limiting, party errors, persistence across sessions |
| Backend | 29 | Auth, validation, rate limiting, characters, session tickets, server-only routes |

Open **Window > General > Test Runner**, or run from the command line:

```
Unity -batchmode -projectPath . -runTests -testPlatform EditMode -testResults TestResults.xml
Unity -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults TestResults.xml

cd backend
npm test
```

## Requirements

- Unity 6000.3 or newer
- Universal Render Pipeline, Input System, UI Toolkit, Netcode for GameObjects 2.14 and Unity Transport (all resolved by the package manifest)
- Node.js 20 or newer for the backend
- Optional: MongoDB 7 and Docker for the unverified deployment path

## License

MIT. See [LICENSE](LICENSE).

Built by Mario Antolovic · [mario-gamedev.com](https://mario-gamedev.com)
