using Mirror;
using System;

namespace CardClash
{
    /// <summary>
    /// Routes server-side room and deck network messages to the appropriate services/controllers,
    /// including player turn authorization before processing deck operations.
    /// </summary>
    internal sealed class ServerMessageHandler
    {
        private readonly ServerRoomRepository _serverRepo;
        private readonly RoomService _roomService;
        private readonly MatchService _matchService;
        private readonly QuickMatchService _quickMatchService;
        private readonly Action<NetworkConnectionToClient> _sendRoomList;

        public ServerMessageHandler(ServerRoomRepository serverRepo, RoomService roomService,
            MatchService matchService, QuickMatchService quickMatchService, Action<NetworkConnectionToClient> sendRoomList)
        {
            _serverRepo = serverRepo;
            _roomService = roomService;
            _matchService = matchService;
            _quickMatchService = quickMatchService;
            _sendRoomList = sendRoomList;
        }

        [ServerCallback]
        internal void OnServerRoomMessage(NetworkConnectionToClient conn, ServerRoomMessage msg)
        {
            switch (msg.serverRoomOperation)
            {
                case ServerRoomOperation.Create:
                    _roomService.CreateRoom(conn, msg.maxPlayers, msg.startingCards, msg.allowStacking,
                        msg.noPowerCardFinish, msg.playSameNumber, msg.maxCardsPerTurn);
                    break;

                case ServerRoomOperation.Join:
                    _roomService.JoinRoom(conn, msg.roomCode);
                    break;

                case ServerRoomOperation.Leave:
                    _roomService.LeaveRoom(conn);
                    break;

                case ServerRoomOperation.Cancel:
                    _roomService.CancelRoom(conn);
                    break;

                case ServerRoomOperation.List:
                    _sendRoomList(conn);
                    break;

                case ServerRoomOperation.Ready:
                    _roomService.ToggleReady(conn, msg.roomCode);
                    break;

                case ServerRoomOperation.QuickMatchJoin:
                    _quickMatchService.JoinQueue(conn);
                    break;

                case ServerRoomOperation.QuickMatchCancel:
                    _quickMatchService.LeaveQueue(conn);
                    break;

                case ServerRoomOperation.GameLoading:
                    _matchService.StartGameLoading(conn);
                    break;

                case ServerRoomOperation.Start:
                    _matchService.StartMatch(conn);
                    break;
            }
        }

        [ServerCallback]
        private bool TryGetMatchController(NetworkConnectionToClient conn, out CardGameController controller)
        {
            controller = null;

            // Find which room this connection's player is in via NetworkMatch
            if (conn.identity == null) return false;

            if (!conn.identity.TryGetComponent<NetworkMatch>(out var networkMatch))
                return false;

            Guid roomCode = networkMatch.matchId;
            return _serverRepo.MatchControllers.TryGetValue(roomCode, out controller);
        }


        [ServerCallback]
        internal void OnServerDeckMessage(NetworkConnectionToClient conn, ServerDeckMessage msg)
        {
            // Validate connection.
            if (conn == null || conn.identity == null)
                return;

            // Ensure the connection belongs to a valid match.
            if (!TryGetMatchController(conn, out var controller) || controller == null)
                return;

            // QuitMatch is allowed regardless of whose turn it is.
            if (msg.serverDeckOperation == ServerDeckOperation.QuitMatch)
            {
                _matchService.QuitMatch(conn, controller);
                return;
            }

            // All other deck operations require the current player's authorization.
            if (!controller.IsCurrentPlayer(conn))
                return;

            // Dispatch authorized deck operations.
            switch (msg.serverDeckOperation)
            {
                case ServerDeckOperation.PlayCard:
                    controller.HandlePlayerCard(conn, msg.Card, msg.chosenWildColor);
                    break;

                case ServerDeckOperation.PlayMultipleCards:
                    controller.HandlePlayerCards(conn, msg.Cards, msg.chosenWildColor);
                    break;

                case ServerDeckOperation.DrawCard:
                    controller.HandleDrawCard(conn);
                    break;

                case ServerDeckOperation.PassTurn:
                    controller.HandlePassTurn(conn);
                    break;

                case ServerDeckOperation.CallLastCard:
                    controller.HandleLastCardCall(conn);
                    break;

                default:
                    return;
            }
        }

    }
}
