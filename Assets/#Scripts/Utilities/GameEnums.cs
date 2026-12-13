namespace CardClash
{
    #region Enums
    public enum ScreenType
    {
        Room,
        Game,
        Login,
        MainScreen,
        Lobby,
        Settings,
        Loading,
        RoomInfo,
        HouseRules,
        Instructions,
        ConnectionError,
        MatchFound,
        GameLoading
    }

    public enum NotificationType
    {
        Red,
        Blue,
        Green,
        Yellow,
        LastCard
    }

    public enum HouseRulePreset
    {
        Classic,
        Fast,
        Chaos,
        Custom
    }

    public enum ConnectionErrorType
    {
        NoInternet,
        ConnectionLost,
        ConnectionTimeout,
        ServerUnavailable
    }

    public enum ServerRoomOperation : byte
    {
        None,
        Create,
        Join,
        Leave,
        List,
        GameLoading,
        Start,
        Ready,
        Cancel,
        QuickMatchJoin,
        QuickMatchCancel
    }

    public enum ServerDeckOperation : byte
    {
        None = 0,
        DrawCard = 1,  
        PlayCard = 2, 
        PassTurn = 3,
        QuitMatch = 4,
        CallLastCard = 5,
        PlayMultipleCards = 6,
    }

    public enum ClientRoomOperation : byte
    {
        None,
        Created,
        Joined,
        Left,
        Cancelled,
        UpdateRoom,
        ListUpdated,
        GameLoaded,
        Started,
        MatchEndedByOwner, 
        MatchEndedByTimeout,
        Error,
        QuickMatchQueued,
        QuickMatchFound,
        QuickMatchCancelled
    }

    public enum ClientDeckOperation : byte
    {
        None = 0,
        DeckCreated = 1,
        CardDealt = 2,
        CardPlayed = 3,
        CardDrawn = 4,
        DeckReshuffled = 5,
        Error = 6,
        StackedDraw = 7,
        PlayerQuit = 8,
        LastCardCalled = 9,   
        LastCardPenalty = 10,
    }

    #endregion
}