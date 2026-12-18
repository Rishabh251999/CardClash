using Mirror;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CardClash
{
    internal sealed class MatchService
    {
        private readonly ServerRoomRepository _repo;
        private readonly CardGameController _matchControllerPrefab;
        private readonly Action _sendRoomList;
        private readonly DeckRulesSO _deckRulesSO;

        public MatchService(ServerRoomRepository repo, CardGameController matchControllerPrefab, DeckRulesSO deckRulesSO, Action sendRoomList)
        {
            _repo = repo;
            _matchControllerPrefab = matchControllerPrefab;
            _deckRulesSO = deckRulesSO;
            _sendRoomList = sendRoomList;
        }

        #region Start Match

        internal void StartGameLoading(NetworkConnectionToClient conn)
        {
            if (conn == null)
                return;

            if (!_repo.PlayerRooms.TryGetValue(conn, out var roomCode) || 
                !_repo.RoomConnections.TryGetValue(roomCode, out var connections))
                return;

            foreach (var playerConn in connections)
            {
                playerConn.SendWithQuality(new ClientRoomMessage
                {
                    clientRoomOperation = ClientRoomOperation.GameLoaded,
                });
            }
        }

        private void BeginMatch(Guid roomCode, IReadOnlyList<NetworkConnectionToClient> players, RoomInfo roomInfo)
        {
            CardGameController matchController = null;

            try
            {
                matchController = UnityEngine.Object.Instantiate(_matchControllerPrefab);
                matchController.GetComponent<NetworkMatch>().matchId = roomCode;

                NetworkServer.Spawn(matchController.gameObject);

                _repo.MatchControllers.Add(roomCode, matchController);

                CardDeck deck = new();
                deck.BuildDeck(_deckRulesSO);

                _repo.RoomDecks.Add(roomCode, deck);

                foreach (var playerConn in players)
                {
                    var player = UnityEngine.Object.Instantiate(NetworkManager.singleton.playerPrefab);
                    player.GetComponent<NetworkMatch>().matchId = roomCode;

                    if (playerConn.identity != null)
                        NetworkServer.ReplacePlayerForConnection(playerConn, player, ReplacePlayerOptions.Destroy);
                    else
                        NetworkServer.AddPlayerForConnection(playerConn, player);

                    matchController.AddPlayer(playerConn, _repo.PlayerInfos[playerConn]);

                    var info = _repo.PlayerInfos[playerConn];
                    info.isReady = false;
                    _repo.PlayerInfos[playerConn] = info;

                    playerConn.SendWithQuality(new ClientRoomMessage 
                    { 
                        clientRoomOperation = ClientRoomOperation.Started, 
                        roomCode = roomCode 
                    });
                }

                matchController.StartGame(deck, roomInfo.startingCards, roomInfo.allowStacking, roomInfo.noPowerCardFinish, 
                    roomInfo.playSameNumber, roomInfo.maxCardsPerTurn);

                foreach (var playerConn in players)
                    _repo.PlayerRooms.Remove(playerConn);

                roomInfo.isStarted = true;
                _repo.OpenRooms[roomCode] = roomInfo;

                _sendRoomList?.Invoke();
            }
            catch (Exception)
            {
                _repo.MatchControllers.Remove(roomCode);
                _repo.RoomDecks.Remove(roomCode);

                if (matchController != null)
                {
                    matchController.EndMatch();

                    if (matchController.gameObject != null)
                        NetworkServer.Destroy(matchController.gameObject);
                }
            }
        }

        internal void StartMatch(NetworkConnectionToClient conn)
        {
            if (!NetworkServer.active || conn == null)
                return;

            // Only the room owner can start a match.
            if (!_repo.PlayerInfos.TryGetValue(conn, out var ownerInfo) ||
                !ownerInfo.isOwner)
                return;

            if (!_repo.PlayerRooms.TryGetValue(conn, out var roomCode))
                return;

            if (!_repo.OpenRooms.TryGetValue(roomCode, out var roomInfo) || 
                !_repo.RoomConnections.TryGetValue(roomCode, out var connections))
                return;

            var players = connections.ToArray();

            // Validate room state before spawning network objects.
            if (players.Length < 2 || players.Length > roomInfo.maxPlayers)
                return;

            if (players.Any(player => player == null || 
            !_repo.PlayerInfos.TryGetValue(player, out var info) || info.roomCode != roomCode))
            {
                return;
            }

            if (players.Any(player => !_repo.PlayerInfos[player].isReady))
            {
                return;
            }

            if (_matchControllerPrefab == null || NetworkManager.singleton == null || NetworkManager.singleton.playerPrefab == null)
            {
                return;
            }

            // Validate required NetworkMatch components before spawning.
            if (!_matchControllerPrefab.TryGetComponent<NetworkMatch>(out _))
            {
                return;
            }

            if (!NetworkManager.singleton.playerPrefab.TryGetComponent<NetworkMatch>(out _))
            {
                return;
            }

            BeginMatch(roomCode, players, roomInfo);
        }

        internal void StartQuickMatch(IReadOnlyList<NetworkConnectionToClient> players, int startingCards, bool allowStacking, 
            bool noPowerCardFinish, bool playSameNumber)
        {
            if (!NetworkServer.active || players is not { Count: > 0 })
                return;

            var roomCode = Guid.NewGuid();

            var roomInfo = new RoomInfo
            {
                roomCode = roomCode,
                maxPlayers = players.Count,
                startingCards = startingCards,
                allowStacking = allowStacking,
                noPowerCardFinish = noPowerCardFinish,
                playSameNumber = playSameNumber,
                maxCardsPerTurn = 1
            };

            _repo.RoomConnections[roomCode] = new HashSet<NetworkConnectionToClient>(players);

            foreach (var conn in players)
            {
                _repo.PlayerRooms[conn] = roomCode;
            }

            BeginMatch(roomCode, players, roomInfo);
        }

        #endregion

        #region Quit Match

        internal void QuitMatch(NetworkConnectionToClient conn, CardGameController controller)
        {
            if (!NetworkServer.active ||
                conn == null ||
                controller == null)
                return;

            if (!_repo.PlayerInfos.TryGetValue(
                    conn, out var playerInfo))
                return;

            // Owner quitting ends the match for everyone.
            if (playerInfo.isOwner)
            {
                EndMatch(controller);
                return;
            }

            // Remove the player from the active game.
            controller.HandlePlayerQuit(conn);

            playerInfo.isReady = false;
            playerInfo.roomCode = System.Guid.Empty;
            _repo.PlayerInfos[conn] = playerInfo;

            _repo.PlayerRooms.Remove(conn);

            conn.Send(new ClientRoomMessage
            {
                clientRoomOperation = ClientRoomOperation.Left
            });

            _sendRoomList?.Invoke();
        }

        #endregion

        #region End Match

        internal void EndMatch(CardGameController controller)
        {
            if (!NetworkServer.active || controller == null)
                return;

            if (!controller.TryGetComponent<NetworkMatch>(
                    out var networkMatch))
            {
                return;
            }

            var roomCode = networkMatch.matchId;

            controller.EndMatch();

            _repo.RoomDecks.Remove(roomCode);
            _repo.OpenRooms.Remove(roomCode);
            _repo.RoomConnections.Remove(roomCode);
            _repo.MatchControllers.Remove(roomCode);

            if (controller != null)
                NetworkServer.Destroy(controller.gameObject);

            _sendRoomList?.Invoke();
        }

        #endregion
    }
}
