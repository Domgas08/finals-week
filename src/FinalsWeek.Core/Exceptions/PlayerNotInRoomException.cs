namespace FinalsWeek.Core.Exceptions;

public class PlayerNotInRoomException(string roomCode)
    : RoomException(roomCode, $"Player is not in room '{roomCode}'.");