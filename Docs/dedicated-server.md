# Running a dedicated server

The game server is the same Unity player started with `-server`. It opens no window, spawns no local player, validates every connection ticket against the backend and saves characters back to it.

## Flags

| Flag | Meaning |
| --- | --- |
| `-batchmode -nographics` | Standard Unity flags for a headless process. |
| `-server` | Start as a dedicated server. |
| `-port 7777` | UDP port to listen on. |
| `-backend http://127.0.0.1:3000` | Base URL of the account API. |
| `-serverSecret <secret>` | Shared secret sent as `X-Server-Secret` to the server-only API routes. Must match `SERVER_SECRET` on the API. |
| `-offline` | Skip the backend and keep characters in memory. Clients then connect with offline tickets (bots: `-bot -offline`). |
| `-logFile -` | Write the log to stdout, which is what a container wants. |

Every 10 seconds the server prints one status line (this one is from the 40 bot run in the README):

```
[SERVER] tick=3001 players=40 mobs=6 entities=46 tickMsAvg=1.660 tickMsMax=5.021 fps=30 inputsAccepted=105192 inputsRateRejected=0 avgVisiblePerClient=25.0 interestShows=5903 interestHides=3622 interestRepairs=0 parties=0
```

## Windows (verified)

Build with **Tools > MMO Slice > Build > Windows Player**, then:

```
cd backend
npm install
npm start

Builds\Windows\MmoSlice.exe -batchmode -nographics -server -port 7777 -backend http://127.0.0.1:3000 -logFile server.log
Builds\Windows\MmoSlice.exe -autoconnect -username alice -password alice-password -character Aria -class mage
```

A regular player build works as a headless server on Windows. This is the setup the numbers in the README were measured with.

## Linux and Docker (provided, not verified here)

A Linux dedicated server build needs the **Linux Dedicated Server Build Support** module from Unity Hub. With it installed:

1. **Tools > MMO Slice > Build > Linux Dedicated Server** writes `Builds/LinuxServer/MmoServer.x86_64`.
2. Copy `.env.example` to `.env` in the repository root and set `JWT_SECRET` and `SERVER_SECRET`.
3. `docker compose up -d --build` starts MongoDB and the API.
4. `docker compose --profile game up -d --build` also builds and starts the game server image from `server/Dockerfile`.

The game container reads `PORT`, `BACKEND_URL` and `SERVER_SECRET` from its environment and publishes `7777/udp`.

The module was not installed on the machine this project was developed on, so the Linux build, both Docker images and the MongoDB storage path have not been run. The API's storage layer is an interface with an in-memory and a MongoDB implementation; the test suite runs against the in-memory one.

## Headless bots

```
Builds\Windows\MmoSlice.exe -batchmode -nographics -bot -botIndex 7 -ip 127.0.0.1 -port 7777 -backend http://127.0.0.1:3000 -logFile bot7.log
```

Each bot is a full client process: it registers or signs in as `bot_007`, creates a character, requests a session ticket, connects, then roams between camps, fights, retreats when hurt, chats and accepts party invites. It runs the same prediction and reconciliation code as a real client and logs its own counters every 10 seconds. `-latency 80 -jitter 15 -loss 2` adds a simulated link in both directions. `-botSeconds 120` makes it leave and exit after two minutes.

The API limits the auth routes to 30 requests per minute per IP address. Bots on one machine all share `127.0.0.1`, so start the API with a higher `AUTH_RATE_MAX` when launching many of them at once.
