using Mirror;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace CardClash
{
    internal sealed class QuickMatchService
    {
        private const int RequiredPlayers = 4;
        private const int StartingCards = 10;

        private const bool AllowStacking = false;
        private const bool PlaySameNumber = false;
        private const bool NoPowerCardFinish = false;

        private readonly List<NetworkConnectionToClient> _queue = new();

        private readonly Dictionary<Guid, CardDeck> _matchDecks = new();
        private readonly Dictionary<Guid, CardGameController> _matchControllers = new();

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

            if (_queue.Contains(conn))
                return;

            _queue.Add(conn);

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
        private void TryFormMatch()
        {
            if (_queue.Count < RequiredPlayers) return;

            var players = _queue.GetRange(0, RequiredPlayers);
            _queue.RemoveRange(0, RequiredPlayers);

            _matchService.StartQuickMatch(players, StartingCards, AllowStacking, NoPowerCardFinish, PlaySameNumber);
        }
    }
}