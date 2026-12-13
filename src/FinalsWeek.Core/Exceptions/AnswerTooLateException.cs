namespace FinalsWeek.Core.Exceptions;

public class AnswerTooLateException(string roomCode)
    : RoomException(roomCode, "Time is up for this question.");