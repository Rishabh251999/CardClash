using Mirror;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CardClash
{
    /// <summary>
    /// Implements timed grouping matchmaking:
    /// - Collects players for a configurable duration (TimedGroupingWaitTime)
    /// - Creates match immediately if exactly 4 players collected before timeout
    /// - When timeout expires, requeues players if less than 4 and tries next batch
    /// - Strictly enforces 4 players per match (no more, no less)
    /// </summary>
    internal sealed class QuickMatchService
    {
        private const int RequiredPlayers = 4;
        private const int MaximumPlayers = 4;
        private const int StartingCards = 10;
        private const float MatchStartDelay = 5f;
        private const float TimedGroupingWaitTime = 15f;

        private const bool AllowStacking = false;
        private const bool PlaySameNumber = false;
        private const bool NoPowerCardFinish = false;

        /// <summary>Tracks individual player queue entry with join timestamp</summary>
        private sealed class PlayerQueueEntry
        {
            public NetworkConnectionToClient Connection;
            public double JoinTime;
        }

        /// <summary>Group of matched players waiting for game start</summary>
        private sealed class PendingMatch
        {
            public List<NetworkConnectionToClient> Players;
            public double StartTime;
        }

        /// <summary>Batch of players being collected during timed grouping window</summary>
        private sealed class GroupingBatch
        {
            public List<PlayerQueueEntry> Players;
            public double BatchStartTime;
        }

        private readonly List<PlayerQueueEntry> _queue = new();
        private readonly List<PendingMatch> _pendingMatches = new();
        private readonly List<GroupingBatch> _groupingBatches = new();

        private readonly DeckRulesSO _deckRules;
        private readonly MatchService _matchService;
        private readonly ServerRoomRepository _serverRepo;
        private readonly CardGameController _cardGameControllerPrefab;

        internal QuickMatchService(ServerRoomRepository serverRepo, MatchService matchService, CardGameController cardGameControllerPrefab, DeckRulesSO deckRules)
        {
            _serverRepo = serverRepo;
            _matchService = matchService;
            _cardGameControllerPrefab = cardGameControllerPrefab;
            _deckRules = deckRules;
        }

        /// <summary>
        /// Player joins the quick match queue.
        /// Triggers batch creation if this is the first player.
        /// </summary>
        [Server]
        internal void JoinQueue(NetworkConnectionToClient conn)
        {
            if (conn is not { })
                return;

            if (!_serverRepo.PlayerInfos.ContainsKey(conn))
                return;

            if (_serverRepo.PlayerRooms.ContainsKey(conn))
                return;

            // Check if player is already in queue
            if (_queue.Any(e => e.Connection == conn))
                return;

            var entry = new PlayerQueueEntry 
            { 
                Connection = conn, 
                JoinTime = NetworkTime.time 
            };

            _queue.Add(entry);

            conn.Send(new ClientRoomMessage { clientRoomOperation = ClientRoomOperation.QuickMatchQueued });

            Debug.Log($"Player {conn.connectionId} joined Quick Match queue. Queue size: {_queue.Count}");

            // Try to start a new grouping batch if none exists
            TryStartNewBatch();
        }

        /// <summary>
        /// Player cancels quick match request.
        /// Removes from queue or active batches.
        /// </summary>
        [Server]
        internal void LeaveQueue(NetworkConnectionToClient conn)
        {
            // Remove from main queue
            var entry = _queue.FirstOrDefault(e => e.Connection == conn);
            if (entry != null)
            {
                _queue.Remove(entry);
                conn.Send(new ClientRoomMessage { clientRoomOperation = ClientRoomOperation.QuickMatchCancelled });
                return;
            }

            // Remove from grouping batches
            foreach (var batch in _groupingBatches)
            {
                var batchEntry = batch.Players.FirstOrDefault(e => e.Connection == conn);
                if (batchEntry != null)
                {
                    batch.Players.Remove(batchEntry);
                    conn.Send(new ClientRoomMessage { clientRoomOperation = ClientRoomOperation.QuickMatchCancelled });
                    return;
                }
            }
        }

        /// <summary>
        /// Server-side tick. Called repeatedly to process:
        /// 1. Pending matches (countdown before game start)
        /// 2. Grouping batches (timed collection of exactly 4 players)
        /// </summary>
        [Server]
        internal void Tick()
        {
            TickPendingMatches();
            TickGroupingBatches();
        }

        /// <summary>Processes matches waiting for their start delay countdown</summary>
        [Server]
        private void TickPendingMatches()
        {
            for (var i = _pendingMatches.Count - 1; i >= 0; i--)
            {
                var pending = _pendingMatches[i];
                var timer = new NetworkTimer(pending.StartTime, MatchStartDelay);

                if (!timer.HasExpired)
                    continue;

                _pendingMatches.RemoveAt(i);
                pending.Players.RemoveAll(IsStale);

                // Verify we still have 4 players (disconnect protection)
                if (pending.Players.Count != RequiredPlayers)
                {
                    Debug.Log($"Quick Match group has {pending.Players.Count} players " +
                        $"(expected {RequiredPlayers}). Requeuing survivors.");

                    foreach (var conn in pending.Players)
                        JoinQueue(conn);
                    continue;
                }

                _matchService.StartQuickMatch(pending.Players, StartingCards, AllowStacking, 
                    NoPowerCardFinish, PlaySameNumber);
            }
        }

        /// <summary>
        /// Processes grouping batches:
        /// - Immediately forms match if exactly 4 players collected
        /// - When timeout expires:
        ///   - If 4 players: start match
        ///   - If less than 4 players: requeue for next batch
        /// </summary>
        [Server]
        private void TickGroupingBatches()
        {
            for (var i = _groupingBatches.Count - 1; i >= 0; i--)
            {
                var batch = _groupingBatches[i];

                // Remove stale connections from batch
                batch.Players.RemoveAll(e => IsStale(e.Connection));

                // CASE 1: Collected exactly 4 players - form match immediately
                if (batch.Players.Count == RequiredPlayers)
                {
                    var players = batch.Players.Select(e => e.Connection).ToList();
                    _groupingBatches.RemoveAt(i);

                    Debug.Log($"Collected 4 players. Forming match immediately.");
                    FormMatch(players);
                    continue;
                }

                // CASE 2: Timeout expired
                var timer = new NetworkTimer(batch.BatchStartTime, TimedGroupingWaitTime);
                if (timer.HasExpired)
                {
                    _groupingBatches.RemoveAt(i);

                    if (batch.Players.Count == RequiredPlayers)
                    {
                        // Form match with exactly 4 players
                        var players = batch.Players.Select(e => e.Connection).ToList();
                        Debug.Log($"Grouping timeout: Forming match with {players.Count} players.");
                        FormMatch(players);
                    }
                    else
                    {
                        // Insufficient players - requeue for next batch
                        Debug.Log($"Grouping timeout: Only {batch.Players.Count} players " +
                            $"(need {RequiredPlayers}). Requeuing for next batch...");

                        foreach (var entry in batch.Players)
                            JoinQueue(entry.Connection);
                    }
                }
            }
        }

        /// <summary>
        /// Starts a new grouping batch with all waiting players.
        /// Only creates batch if no active batches exist (serial batching).
        /// </summary>
        [Server]
        private void TryStartNewBatch()
        {
            // Only one batch at a time
            if (_groupingBatches.Count > 0)
                return;

            if (_queue.Count == 0)
                return;

            var batch = new GroupingBatch
            {
                Players = new List<PlayerQueueEntry>(_queue),
                BatchStartTime = NetworkTime.time
            };

            _groupingBatches.Add(batch);
            _queue.Clear();

            Debug.Log($"Started grouping batch with {batch.Players.Count} player(s). " +
                $"Waiting {TimedGroupingWaitTime}s to collect {RequiredPlayers} players...");
        }

        /// <summary>
        /// Forms a match group (exactly 4 players) and sends match found notification to all players.
        /// Transitions players to PendingMatch state with countdown timer.
        /// </summary>
        [Server]
        private void FormMatch(List<NetworkConnectionToClient> players)
        {
            if (players.Count != RequiredPlayers)
            {
                Debug.LogError($"FormMatch called with {players.Count} players. Expected {RequiredPlayers}!");
                return;
            }

            var playerInfo = players.Select(c => _serverRepo.PlayerInfos[c]).ToArray();
            var startTime = NetworkTime.time;

            foreach (var conn in players)
            {
                conn.Send(new ClientRoomMessage
                {
                    clientRoomOperation = ClientRoomOperation.QuickMatchFound,
                    playerInfo = playerInfo,
                    matchStartTime = startTime,
                    matchStartDelay = MatchStartDelay
                });
            }

            _pendingMatches.Add(new PendingMatch { Players = players, StartTime = startTime });
        }

        /// <summary>Checks if a connection is still valid and active</summary>
        [Server]
        private bool IsStale(NetworkConnectionToClient conn) =>
            conn == null || !NetworkServer.connections.ContainsValue(conn) ||
            !_serverRepo.PlayerInfos.ContainsKey(conn) || _serverRepo.PlayerRooms.ContainsKey(conn);
    }
}