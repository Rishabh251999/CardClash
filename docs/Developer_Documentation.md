# CardClash — Developer Documentation

**Unity 6000.6.9f1 · Mirror Networking · Server-Authoritative
Architecture**

## 1. Audience & Scope

This document is for developers integrating, extending, or maintaining
the CardClash codebase. It covers architecture, code structure,
gameplay systems, networking contracts, and extension points.

For runtime networking configuration (transports, host/server setup,
client connection), see
[Multiplayer_Setup.md](vscopilot://file?path=D:%5CUNO%5CCardClash%5Cdocs%5CMultiplayer_Setup.md).
For presentation customization (card artwork, UI, sound, music, and the
configuration ScriptableObjects), see
[Customization_Guide.md](vscopilot://file?path=D:%5CUNO%5CCardClash%5Cdocs%5CCustomization_Guide.md).

## 2. High-Level Architecture

CardClash is split into four namespaces under `Assets/#Scripts`, all in
namespace `CardClash`:

| Folder       | Responsibility                                                                                                                        |
|--------------|---------------------------------------------------------------------------------------------------------------------------------------|
| `Core/`      | Match gameplay: deck, turns, card play validation, effects, and match-scene UI wiring                                                 |
| `Network/`   | Mirror `NetworkManager` subclass, connection lifecycle, server/client message dispatch, and room navigation                           |
| `SO/`        | `ScriptableObject` configuration assets (rules, visuals, and settings)                                                                |
| `Utilities/` | Pure C# services (no `MonoBehaviour`), data contracts (`GameModels.cs`, `GameMessages.cs`, `GameEnums.cs`), repositories, and helpers |

**Composition-root pattern:** Mirror requires `[Command]`,
`[ClientRpc]`, and `SyncVar` members to live directly on a
`NetworkBehaviour`. `CardGameController` owns those networking members
and delegates logic to plain `internal sealed` helper classes:

- `TurnManager` — turn order, direction, per-turn timer, and
  pending/stacked draw resolution.
- `CardPlayHandler` — play legality, wild-color handling, house-rule
  enforcement, and last-card bookkeeping.
- `PlayerManager` — player registry (via `PlayerHandRegistry`), opponent
  GUI roster sync, and score calculation.
- `CardHandController`, `GameUIController`, `GameTimerController`, and
  `GameEffectsController` — client-side view and UI concerns.

On the lobby/network side, `GameManager` is a thin `MonoBehaviour`
façade that constructs and forwards to services and handlers such as
`RoomService`, `MatchService`, `QuickMatchService`,
`PlayerReconnectionService`, `ServerConnectionHandler`,
`ServerMessageHandler`, `ClientConnectionHandler`,
`ClientMessageHandler`, and `RoomNavigationController`.

## 3. Card Effects Engine (Strategy Pattern)

Card-specific behavior is decoupled from the controller through
`ICardEffect`:

``` csharp
public interface ICardEffectContext
{
	int PlayerCount { get; }
	void ReverseTurnDirection();
	void SkipNextPlayer();
	void AdvanceTurn();
	uint GetNextPlayerNetId();
	void ForcePlayerDraw(uint targetNetId, int count);
	void AddPendingDraw(CardType type, int count);
}
```

`CardGameController` implements `ICardEffectContext`.
`CardEffectResolver` maps `CardType` to `ICardEffect`:

| CardType                        | Effect class                | Behavior                               |
|---------------------------------|------------------------------|----------------------------------------|
| `Skip`                          | `SkipCardEffect`            | Skips next player, advances turn       |
| `Reverse`                       | `ReverseCardEffect`         | Reverses turn direction, advances turn |
| `DrawTwo`                       | `DrawTwoCardEffect(2)`      | Adds pending draw of 2, advances turn  |
| `WildDrawFour`                  | `WildDrawFourCardEffect(4)` | Adds pending draw of 4, advances turn  |
| Other card types (Number, Wild) | `DefaultCardEffect`         | Advances turn                          |

**To add a card type:** add a `CardType` enum value, implement
`ICardEffect`, register it in `CardEffectResolver`, and extend
`CardDeck.BuildDeck` and `CardVisualDatabaseSO` for sprite lookup (see
the [Customization Guide](vscopilot://file?path=D:%5CUNO%5CCardClash%5Cdocs%5CCustomization_Guide.md)
for the sprite side of this).

## 4. Turn & Draw Resolution (`TurnManager`)

- Wraps `CardTurnStateMachine` (pure turn-order state) and tracks
  `_playersWhoDrewThisTurn` (`HashSet<uint>`) to prevent double-draws.
- `SetNextTurn(netId)` restarts the per-turn countdown coroutine. If
  there is a pending stacked draw (`_controller.HasPendingDraw`) that
  the new player cannot counter-stack, it resolves through
  `ResolvePendingDraw`.
- `TurnTimerRoutine` enforces `GameRulesSO.TurnTimeLimit`: on timeout it
  resolves a pending draw or auto-draws one card (with
  `isPenalty: true`, triggering a sound) and advances the turn.
- Stacking support (`PlayerHasMatchingStackCard`) is gated by the room’s
  `AllowStacking` house rule and requires the current player to hold a
  card of `PendingDraw.Type`.
- Public surface used elsewhere includes `AdvanceTurn()`,
  `HandleDrawCard(conn)`, `HandlePassTurn(conn)`,
  `IsValidPlayerAction(conn)`, and `IsMyTurn()` (a client-side query via
  `NetworkClient.localPlayer`).

## 5. Play Validation (`CardPlayHandler`)

`HandlePlayerCard(conn, card, chosenWildColor, applyEffect)` runs
server-side and checks:

1.  The match has not ended and the request is a valid action by the
	current player (`TurnManager.IsValidPlayerAction`).
2.  `IsPlayableAgainstTop(card)` confirms legality against the current
	discard or stack requirement.
3.  The `NoPowerCardFinish` house rule: rejects a play that would end
	the game on the player’s last card if that card is a power card.
4.  Wild and Wild Draw Four require a non-`None` `chosenWildColor`. The
	controller’s `color` field on the card is overwritten before
	discard, and a `NotificationType` (Red/Blue/Green/Yellow) is
	broadcast.
5.  Multi-card “play same number” stacking is bounded by the room’s
	`maxCardsPerTurn` (2–4), and is available only when the
	`PlaySameNumber` house rule is enabled.

Errors are returned to the originating client as
`ClientDeckOperation.Error` with a human-readable `errorMessage`,
allowing the UI to display rejected plays.

## 6. Deck (`CardDeck`)

`CardDeck` is a plain C# class, not a `NetworkBehaviour`, and is invoked
server-side. Draw and discard piles are `List<GameCard>`.

- `BuildDeck(DeckRulesSO rules)` constructs the deck from the rules
  asset. **Important:** card creation order is interleaved (one Skip,
  one Reverse, and one DrawTwo per round, and likewise for
  Wild/WildDrawFour) to match `Card.PopulateCardSprites()` ordering. If
  this loop changes, check that method for alignment.
- `TryDraw` reshuffles the discard pile into the draw pile when empty,
  keeping the top discard card in place. Shuffling uses Fisher-Yates.
- `DrawMultiple(count, hand)` returns the actual number drawn, which may
  be lower than requested if both piles are exhausted.

## 7. Player & Scoring (`PlayerManager`)

- `PlayerManager` wraps `PlayerHandRegistry`, the authoritative source
  of truth for card ownership. Hands are not broadcast to other clients;
  a hand is sent only to its owner.
- It maintains a client-side `GamePlayerGUI` roster synchronized through
  a `SyncIDictionary<uint, PlayerGameInfo>` callback
  (`HandlePlayerDataChanged`). The callback handles add, update, and
  remove operations and re-indexes GUI slots by seat order
  (`PlayerOrder`).
- `CalculateFinalScores(out winnerNetId)` uses UNO-style scoring: Number
  = 7, Skip/Reverse/DrawTwo = 20, Wild/WildDrawFour = 50 points per card
  remaining in hand. The lowest total wins.

### 7.1 Player Hand Storage (`PlayerHandRegistry`)

`PlayerHandRegistry` is a plain C# registry owned through
`PlayerManager`. It stores player records, hands, and last-drawn-card
tracking in dictionaries keyed by `netId`.

Its responsibilities include registering and removing players,
retrieving and mutating a player’s hand, and tracking the last drawn
card. Keep this registry authoritative on the server. Do not synchronize
every player’s private hand to every client; send private hand data only
to the owning player.

## 8. Networking Message Contracts (`GameMessages.cs`)

All listed messages are Mirror `NetworkMessage` structs. Prefer
extending these message contracts over adding SyncVars when the state is
request/response or event-shaped.

| Message                | Direction       | Purpose                                                                                                                     |
|------------------------|-----------------|-------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| `ServerRoomMessage`    | Client → Server | Create/Join/Leave/Ready/Cancel/Start/QuickMatch operations; uses `ServerRoomOperation`                                      |
| `ServerDeckMessage`    | Client → Server | DrawCard/PlayCard/PassTurn/QuitMatch/CallLastCard/PlayMultipleCards; carries `GameCard`, `GameCard[]`, or chosen wild color |
| `ClientRoomMessage`    | Server → Client | Room lifecycle results, `RoomInfo[]` listings, `PlayerRoomInfo[]` rosters, RTT/match-start timing, and `NetworkQuality`     |
| `ClientDeckMessage`    | Server → Client | Deck/hand/discard synchronization, `CanPlayDrawnCard` hint, and error messages                                              |
| `SetPlayerInfoMessage` | Client → Server | Username and session ID, used for reconnection keying                                                                       |

`ServerDeckOperation`, `ClientDeckOperation`, `ServerRoomOperation`, and
`ClientRoomOperation` (in `GameEnums.cs`) are dispatch keys consumed by
`ServerMessageHandler` and `ClientMessageHandler`. When adding an
operation, extend the relevant enum and the corresponding handler
switch. Create a new message struct only when the payload shape
genuinely differs.

### 8.1 Server Message Authorization

Message dispatch is not authorization by itself. In
`ServerMessageHandler.OnServerDeckMessage`, the handler resolves the
match controller and checks the requested operation. `QuitMatch` is
handled before the current-player gate; other deck operations are gated
through `controller.IsCurrentPlayer(conn)`.

Keep this distinction when extending the handler:

- Treat each incoming client message as untrusted input.
- Preserve the current-player authorization check for turn-bound deck
  actions.
- Validate `QuitMatch` independently: confirm that the connection
  belongs to the relevant match before allowing it to leave.
- Keep gameplay validation on the server. A client-side UI restriction
  or a successfully dispatched message does not prove that an action is
  legal.
- For new operations, decide explicitly whether they require
  current-turn authorization, match membership, ownership checks, or
  another server-side rule.

## 9. Room & Matchmaking Services

- `RoomService` performs CRUD over `ServerRoomRepository` dictionaries
  (`OpenRooms`, `RoomConnections`, `PlayerInfos`, `PlayerRooms`). It
  enforces one room per connection and capacity checks. After mutating
  state, it re-broadcasts `GetRoomPlayers`/`BroadcastRoomUpdate` and
  triggers `_sendRoomList`; follow this pattern for new room operations.
- `QuickMatchService` uses `RequiredPlayers = 4`,
  `TimedGroupingWaitTime = 10f`, and `MatchStartDelay = 5f`. Its state
  moves from `_queue` to `GroupingBatch` (collecting players up to
  timeout or capacity), then `PendingMatch` (countdown), then
  `MatchService.StartQuickMatch`. `GameManager` ticks it from the server
  `Update()`. Stale-connection pruning (`IsStale`) runs each tick.
- `PlayerReconnectionService` keys disconnected room players by
  `sessionId` in `ServerRoomRepository.DisconnectedRoomPlayers`, rather
  than by the connection that is lost. A 60-second grace coroutine
  (`RoomReconnectGraceSeconds`) is used. Reconnection is triggered while
  handling `SetPlayerInfoMessage` through `TryReconnect`, restoring the
  room seat and resetting `isReady = false`.

This section describes the code-level services. For how to actually
run/host a server, pick a transport, and connect clients to it, see
[Multiplayer_Setup.md](vscopilot://file?path=D:%5CUNO%5CCardClash%5Cdocs%5CMultiplayer_Setup.md).

## 10. Synchronized Player Roster

The player-facing roster is synchronized separately from private card
hands. The documented implementation uses Mirror’s
`SyncIDictionary<uint, PlayerGameInfo>` and a change callback
(`HandlePlayerDataChanged`) to update the client-side `GamePlayerGUI`
roster.

If the project contains a project-specific wrapper such as
`CustomSyncDictionary`, verify its actual implementation and usage
before documenting or relying on that name. Keep synchronized roster
data limited to information intended for other players to see. Do not
use roster synchronization as a mechanism for broadcasting private
hands.

## 11. Extension Checklist

| Task                         | Where to touch                                                                                                                              |
|------------------------------|-----------------------------------------------------------------------------------------------------------------------------------------------|
| New card type                | `CardType` enum, `ICardEffect` implementation, `CardEffectResolver`, `CardDeck.BuildDeck`, `CardVisualDatabaseSO`                           |
| New house rule               | `RoomInfo`, `ServerRoomMessage`/`ClientRoomMessage` fields, `HouseRulesPanel` UI toggle, and relevant `CardPlayHandler`/`TurnManager` logic |
| New room/deck operation      | Relevant `ServerXOperation`/`ClientXOperation` enum value and handler switch in `ServerMessageHandler`/`ClientMessageHandler`               |
| New transport/hosting target | `CardNetworkManager` transport field; Edgegap assets under `Assets/Mirror/Hosting/Edgegap`; see [Multiplayer_Setup.md](vscopilot://file?path=D:%5CUNO%5CCardClash%5Cdocs%5CMultiplayer_Setup.md) |
| Rebalance scoring            | Point table in `PlayerManager.CalculateFinalScores`                                                                                         |
| Reskin cards / UI / audio    | See [Customization_Guide.md](vscopilot://file?path=D:%5CUNO%5CCardClash%5Cdocs%5CCustomization_Guide.md)                                   |

## 12. Known Limitations & Contributor Notes

- Hands are authoritative server-side only (`PlayerHandRegistry`). Never
  add synchronization that exposes another player’s hand to all clients.
- `CardDeck.BuildDeck` creation order is coupled to
  `Card.PopulateCardSprites()`. Keep them aligned.
- `QuickMatchService` hard-codes `RequiredPlayers = 4` and fixed
  `StartingCards = 10` plus house-rule defaults (no stacking, no
  play-same-number). These differ from the configurable private-room
  path in `RoomService`.
- Mirror’s `[Server]`, `[ServerCallback]`, and `[ClientCallback]`
  attributes are important for Mirror’s code generation (weaver); do not
  remove them casually during refactoring.
- `TurnManager`, `CardPlayHandler`, and `PlayerManager` are
  `internal sealed` and take a `CardGameController` reference. They are
  intended to remain within that composition boundary.
- The exact UI/audio folder layout and audio playback manager names are
  not specified here; inspect current scene, prefab, and asset
  references rather than assuming names.
- Verify configured `.asset` values in Unity. Serialized values can
  differ from the defaults declared in the corresponding C# classes
  (see [Customization_Guide.md](vscopilot://file?path=D:%5CUNO%5CCardClash%5Cdocs%5CCustomization_Guide.md)
  for the known `GameRules.asset`/`DeckRules.asset` drift).
- Keep the `QuitMatch` membership check distinct from the current-player
  check, and validate every new client-requested operation on the
  server.
