using Mirror;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CardClash
{
    internal sealed class QuickMatchService
    {
        private const int RequiredPlayers = 4;
        private const int StartingCards = 10;
        private const float MatchStartDelay = 5f;

        private const bool AllowStacking = false;
        private const bool PlaySameNumber = false;
        private const bool NoPowerCardFinish = false;

        private sealed class PendingMatch
        {
            public List<NetworkConnectionToClient> Players;
            public double StartTime;
        }

        private readonly List<NetworkConnectionToClient> _queue = new();
        private readonly List<PendingMatch> _pendingMatches = new();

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

        [Server]
        internal void JoinQueue(NetworkConnectionToClient conn)
        {
            if (conn is not { })
                return;

            if (!_serverRepo.PlayerInfos.ContainsKey(conn))
                return;

            if (_serverRepo.PlayerRooms.ContainsKey(conn))
                return;

            if (_queue.Contains(conn))
                return;

            _queue.Add(conn);

            conn.Send(new ClientRoomMessage { clientRoomOperation = ClientRoomOperation.QuickMatchQueued });

            Debug.Log($"Player {conn.connectionId} joined Quick Match queue. Queue size: {_queue.Count}");

            TryFormMatch();
        }

        [Server]
        internal void LeaveQueue(NetworkConnectionToClient conn)
        {
            if (_queue.Remove(conn))
                conn.Send(new ClientRoomMessage { clientRoomOperation = ClientRoomOperation.QuickMatchCancelled });
        }

        [Server]
        internal void Tick()
        {
            for (var i = _pendingMatches.Count - 1; i >= 0; i--)
            {
                var pending = _pendingMatches[i];
                var timer = new NetworkTimer(pending.StartTime, MatchStartDelay);

                if (!timer.HasExpired)
                    continue;

                _pendingMatches.RemoveAt(i);

                pending.Players.RemoveAll(IsStale);

                if (pending.Players.Count < RequiredPlayers)
                {
                    Debug.Log("Quick Match group broke up before starting; requeuing survivors.");

                    foreach (var conn in pending.Players)
                        JoinQueue(conn);

                    continue;
                }

                _matchService.StartQuickMatch(pending.Players, StartingCards, AllowStacking, NoPowerCardFinish, PlaySameNumber);
            }
        }

        [Server]
        private void TryFormMatch()
        {
            _queue.RemoveAll(IsStale);

            while (_queue.Count >= RequiredPlayers)
            {
                var players = _queue.GetRange(0, RequiredPlayers);
                _queue.RemoveRange(0, RequiredPlayers);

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
        }

        [Server]
        private bool IsStale(NetworkConnectionToClient conn) => conn == null || !NetworkServer.connections.ContainsValue(conn) ||
            !_serverRepo.PlayerInfos.ContainsKey(conn) || _serverRepo.PlayerRooms.ContainsKey(conn);
    }
}