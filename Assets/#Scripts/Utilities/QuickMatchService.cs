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
        private readonly ServerRoomRepository _serverRepo;
        private readonly CardGameController _cardGameControllerPrefab;

        internal QuickMatchService(ServerRoomRepository serverRepo, CardGameController cardGameControllerPrefab, DeckRulesSO deckRules)
        {
            _serverRepo = serverRepo;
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

            _serverRepo.WaitingConnections.Add(conn);

            _queue.Add(conn);

            Debug.Log($"Player {conn.connectionId} joined Quick Match queue. Queue size: {_queue.Count}");
        }
    }
}