# CardClash — Multiplayer Setup

**Mirror Networking · KCP / SimpleWeb / Edgegap Transports**

## 1. Overview

CardClash uses [Mirror Networking](https://mirror-networking.com/) with
a server-authoritative architecture. Networking is driven by
`CardNetworkManager` (a `Mirror.NetworkManager` subclass) placed on a
persistent, `dontDestroyOnLoad` object in `Assets/Scenes/Game Scene.unity`.
That same scene is used for `onlineScene`; `offlineScene` is left empty
because screen switching (login, lobby, match, etc.) is handled in-place
by `UIManager`, not by loading separate Unity scenes.

This guide covers the runtime networking configuration: transports,
host/server setup, and client connection. For the code-level
room/matchmaking services (`RoomService`, `QuickMatchService`,
`PlayerReconnectionService`), see
[Developer_Documentation.md §9](vscopilot://file?path=D:%5CUNO%5CCardClash%5Cdocs%5CDeveloper_Documentation.md).

## 2. Transport Configuration

The shipped `CardNetworkManager` instance uses Mirror's **KCP transport**
(`kcp2k.KcpTransport`) by default:

| Setting       | Shipped value |
|---------------|---------------|
| Transport     | `KcpTransport` (reliable UDP) |
| Port          | `7777`        |
| DualMode      | Enabled (IPv4 + IPv6) |
| networkAddress (client) | `localhost` |
| maxConnections | `100`        |
| sendRate       | `60`         |

Other transports are bundled under `Assets/Mirror/Transports/` and can
be swapped in by assigning a different transport component to the
`Transport` field on the `CardNetworkManager` GameObject:

- **KCP** (`Assets/Mirror/Transports/KCP`) — default. Reliable UDP,
  good for desktop/mobile builds and low-latency LAN/WAN play.
- **SimpleWeb** (`Assets/Mirror/Transports/SimpleWeb`) — WebSocket
  transport required for **WebGL** builds (WebGL cannot use raw UDP/TCP
  sockets). Also usable for non-WebGL builds that need to traverse
  strict HTTP(S)-only networks.
- **Edgegap** (`Assets/Mirror/Transports/Edgegap`, plus the hosting
  integration under `Assets/Mirror/Hosting/Edgegap`) — for relaying
  connections through or deploying to Edgegap's cloud hosting (see §5).

Only one transport can be active on the `NetworkManager` at a time.
When switching platforms (e.g. adding a WebGL build target), confirm
the active transport supports that platform before testing
connectivity.

## 3. Host / Server Configuration

`CardNetworkManager.headlessStartMode` is set to **Server**: when the
build runs headless/in batch mode (no graphics device — e.g. a
dedicated server build or `-batchmode -nographics`), Mirror
automatically calls `StartServer()` instead of waiting for user input.
This lines up with the Unity **Dedicated Server** support module and
the Linux IL2CPP toolchain package
(`com.unity.toolchain.win-x86_64-linux`) already listed in
`Packages/manifest.json`, which lets you build a Linux dedicated server
from a Windows machine.

To run a local host (server + client in the same process) for testing:

1.  Open `Assets/Scenes/Game Scene.unity` and enter Play Mode, or make
	a build and run it normally (non-headless). The game's menu flow
	does not currently expose a dedicated "Host" button in the UI
	scripts reviewed; hosting is primarily driven by the headless
	dedicated-server path described above plus client connections. If
	you need an explicit host button while iterating, Mirror's
	`NetworkManager.StartHost()` can be wired to a temporary UI/debug
	action — confirm against the current UI code before relying on
	this for production.
2.  To run a true dedicated server build: select the **Dedicated
	Server** build target in Build Profiles, build, and run the
	resulting executable with `-batchmode -nographics`. Because
	`headlessStartMode` is `Server`, it will start listening on the
	configured transport/port automatically.
3.  Server-side state resets on `OnStartServer()`
	(`ServerConnectionHandler.InitializeServerData`), clearing any
	in-memory rooms from a previous run.

Relevant `CardNetworkManager`/Mirror fields to review before hosting
for real players:

- `maxConnections` (`100` shipped) — raise/lower for your expected
  player count.
- `disconnectInactiveConnections` / `disconnectInactiveTimeout` — opt in
  if you want Mirror to drop silent connections automatically.
- `authenticator` — unset by default; add a `NetworkAuthenticator` if
  you need connection-level auth beyond the app-level
  `SetPlayerInfoMessage` username/session flow.

## 4. Client Connection

Clients connect using `NetworkManager.singleton.StartClient()`
(invoked from `LoadingManager` once the loading screen reaches full
progress). The target address/port come from the `NetworkManager`'s
`networkAddress` field and the active transport's port:

- For local testing, leave `networkAddress` as `localhost` and run a
  host/server in the same Editor session or on the same machine.
- For **LAN** play, set `networkAddress` to the host machine's LAN IP
  address and make sure the host's firewall allows inbound traffic on
  the transport port (`7777` for KCP by default).
- For **WAN** play against a self-hosted server, forward the transport
  port through the router/firewall to the host machine, and set
  `networkAddress` to the public IP or DNS name.
- For **cloud-hosted** servers (e.g. via Edgegap), set `networkAddress`
  to the address Edgegap provides for the deployment (see §5).

`networkAddress` and the transport port are serialized on the
`CardNetworkManager` component in the scene/prefab; change them there
for a build, or set `NetworkManager.singleton.networkAddress` from code
before calling `StartClient()` if you need runtime-configurable server
addresses (e.g. a server-browser/IP-entry UI).

After the transport-level connection succeeds, `ClientConnectionHandler`
sends a `SetPlayerInfoMessage` (username + a locally persisted
`SessionId` from `PlayerPrefs`) so the server can register the player
and support reconnection (see §6 and
[Developer_Documentation.md §9](vscopilot://file?path=D:%5CUNO%5CCardClash%5Cdocs%5CDeveloper_Documentation.md)).

## 5. Cloud Hosting with Edgegap

The project bundles Mirror's Edgegap hosting integration under
`Assets/Mirror/Hosting/Edgegap` (editor window `EdgegapWindowV2`) and
an Edgegap relay transport under
`Assets/Mirror/Transports/Edgegap`. Use the Edgegap window
(`Tools` menu, under the Mirror/Edgegap entry) to build, containerize,
and deploy a dedicated server build to Edgegap's cloud, then point
clients' `networkAddress` at the deployment's connection info. Refer to
Edgegap's own documentation linked from that window for account setup
and deployment-specific steps, since those are external to this
repository.

## 6. Local Multiplayer Testing Workflow

Use a repeatable local test setup when validating gameplay and
networking changes:

1.  Run one instance as the host/server and connect one or more client
	instances (Unity's multiplayer Play Mode, or an Editor instance
	plus one or more standalone builds).
2.  Create or join a room and verify that the roster and ready state
	update on every participant.
3.  Start a match and confirm that each client sees the correct turn,
	public discard/deck state, and only its own private hand.
4.  Exercise draw, play, pass, wild-color selection, stacking (when
	enabled), and last-card behavior.
5.  Test rejected actions, including attempts to act out of turn or
	play an invalid card. Confirm the server rejects them and the
	client receives a readable error.
6.  Test disconnect and reconnection using the session ID flow and
	verify that the player returns to the expected room seat within the
	60-second reconnect grace period.
7.  Repeat relevant tests after changing ScriptableObject rule values,
	card sprites, UI prefabs, sound effects, or music (see the
	[Customization_Guide.md](vscopilot://file?path=D:%5CUNO%5CCardClash%5Cdocs%5CCustomization_Guide.md)).

For multiplayer behavior, test with separate client processes or builds
where practical; a single local view cannot fully validate message
routing, ownership, or privacy.
