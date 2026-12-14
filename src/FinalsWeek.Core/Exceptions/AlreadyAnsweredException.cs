namespace FinalsWeek.Core.Exceptions;

public class AlreadyAnsweredException(string roomCode)
    : RoomException(roomCode, "Player has already submitted an answer for the current question.");