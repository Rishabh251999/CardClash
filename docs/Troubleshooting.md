# CardClash — Troubleshooting

**Common Import, Setup, Networking, and Runtime Issues**

## 1. Import & Setup Issues

**Unity opens the project with compiler errors or a version-mismatch
warning.**
The project is pinned to **Unity 6000.6.9f1**
(`ProjectSettings/ProjectVersion.txt`). Install that exact version
through Unity Hub and reopen the project. Mixing Unity versions can
leave stale `Library/` cache data that causes spurious compile errors —
if problems persist after matching the version, close Unity and delete
the `Library/` folder to force a clean reimport.

**Package resolution errors in the Console on first open.**
Confirm you have internet access the first time you open the project,
so the Unity Package Manager can resolve the packages listed in
`Packages/manifest.json`. If a specific package fails to resolve,
check `Window > Package Manager` for the exact error and retry; some
packages (e.g. the Linux IL2CPP toolchain, dedicated server support)
are only needed if you intend to build a dedicated server (see
[Multiplayer_Setup.md](vscopilot://file?path=D:%5CUNO%5CCardClash%5Cdocs%5CMultiplayer_Setup.md)).

**Mirror-related weaver errors (e.g. "no write function" / "no read
function" for a type used in a `[Command]`, `[ClientRpc]`, or
`SyncVar`).**
Mirror's weaver generates serialization code at compile time for
networked members. If you add a new type to a networked message or
`SyncVar`, make sure Mirror has (or you've written) a reader/writer for
it, and that `[Server]`/`[ServerCallback]`/`[ClientCallback]` attributes
are present where expected — removing them is a common cause of new
weaver or runtime authority errors.

**A "TMP Essential Resources" import prompt appears.**
Accept it — the project's UI depends on TextMesh Pro. If you previously
dismissed it, re-trigger it from
`Window > TextMeshPro > Import TMP Essential Resources`.

**DOTween shows a setup/upgrade prompt or missing-module errors.**
Open `Tools > Demigiant > DOTween Utility Panel` and run **Setup
DOTween...** to (re)generate module wiring under
`Assets/Plugins/Demigiant/DOTween`. This is only needed if DOTween was
upgraded or the `Modules`/generated files are missing; a fresh clone of
the repository should already have DOTween configured.

## 2. Networking Issues

**Client can't connect to a local host/server.**
Confirm the `CardNetworkManager`'s `networkAddress` matches where the
server/host is actually running (default is `localhost` for same-machine
testing) and that the transport's port (`7777` for the default KCP
transport) isn't blocked by a local firewall or already in use by
another process.

**Client can't connect over LAN or WAN.**
- LAN: `networkAddress` must be the host machine's LAN IP, and the
  host's OS firewall must allow inbound traffic on the transport port.
- WAN: the router/firewall in front of the host must forward the
  transport port to the host machine, and `networkAddress` must be the
  public IP/DNS name, not `localhost`.
- See [Multiplayer_Setup.md §4](vscopilot://file?path=D:%5CUNO%5CCardClash%5Cdocs%5CMultiplayer_Setup.md)
  for details.

**WebGL build can't connect at all.**
WebGL cannot open raw UDP/TCP sockets, so the default **KCP** transport
will not work there. Switch the `CardNetworkManager`'s `Transport` field
to **SimpleWeb** (`Assets/Mirror/Transports/SimpleWeb`) before building
for WebGL.

**Dedicated server build doesn't start listening.**
Confirm the build was made with the **Dedicated Server** build target
(or run with `-batchmode -nographics`), since `CardNetworkManager`
relies on `headlessStartMode = Server` to auto-start the server in a
headless process. A normal non-headless build will not auto-host.

**Players get disconnected or fail to reconnect after a dropped
connection.**
Reconnection is keyed by a `SessionId` persisted in `PlayerPrefs` on the
client and matched server-side within a 60-second grace period
(`PlayerReconnectionService`). If `PlayerPrefs` is cleared (e.g. a
fresh install, or a different machine/profile) a new session ID is
generated and the server will treat it as a new player rather than a
reconnect — this is expected behavior, not a bug.

**A client-rejected action (invalid play, out-of-turn action) doesn't
show an error.**
Server-side validation returns `ClientDeckOperation.Error` with an
`errorMessage`; if nothing appears in the UI, check that the relevant
UI controller is subscribed to and displaying that error path rather
than assuming the message never reached the client.

## 3. Runtime/Gameplay Issues

**A rule value in the Inspector doesn't match what the C# default
suggests.**
Serialized `.asset` values always take precedence over C# field
defaults. For example, `GameRulesSO.cs` defaults
`MissedLastCardPenalty` to `1`, but the shipped `GameRules.asset`
overrides it to `4`. Always check the actual `.asset` instance under
`Assets/#Scripts/SO/Data/` rather than the class source when diagnosing
rule behavior (see
[Customization_Guide.md §2](vscopilot://file?path=D:%5CUNO%5CCardClash%5Cdocs%5CCustomization_Guide.md)).

**`DeckRules.asset` shows YAML keys with no matching C# field
(`DrawTwoPenalty`, `WildDrawFourPenalty`).**
These are harmless leftovers from an earlier version of `DeckRulesSO`;
the actual draw penalties are hardcoded in `CardEffectResolver`. They
disappear the next time the asset is re-saved in the Editor and can be
ignored.

**Quick Match always starts with different rules/starting hand size
than a private room.**
This is expected: `QuickMatchService` hard-codes `RequiredPlayers = 4`,
a fixed `StartingCards = 10`, and conservative house-rule defaults (no
stacking, no play-same-number), independent of the configurable
private-room path in `RoomService`.

**A player's hand appears to other clients, or opponents' hands
leak information.**
This would be a regression of the server-authoritative design:
`PlayerHandRegistry` and private hand messages must only be sent to the
owning connection. If you observe this, check recent changes for new
broadcasts (`ClientRpc`, `SyncVar`, or roster sync) that accidentally
include private hand data — see
[Developer_Documentation.md §7 and §10](vscopilot://file?path=D:%5CUNO%5CCardClash%5Cdocs%5CDeveloper_Documentation.md).

If an issue isn't covered here, check the Unity Console/Editor log and
the server log (if running a dedicated/headless build) for the
underlying exception, and cross-reference the relevant system in
[Developer_Documentation.md](vscopilot://file?path=D:%5CUNO%5CCardClash%5Cdocs%5CDeveloper_Documentation.md).
