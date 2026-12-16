namespace FinalsWeek.Application;

using FinalsWeek.Core;

public record RoomSnapshot(
    string Code,
    RoomState State,
    QuestionPhase Phase,
    int CurrentQuestionIndex,
    int QuestionCount,
    Question? CurrentQuestion,
    IReadOnlyList<RoomPlayer> Players,
    IReadOnlyList<PlayerAnswer> Answers,
    DateTimeOffset? Deadline,
    IReadOnlyList<PlayerScore> Scoreboard)
{
    public static RoomSnapshot From(LiveRoom room) => new(
        room.Code,
        room.State,
        room.Phase,
        room.CurrentQuestionIndex,
        room.Questions.Count,
        room.CurrentQuestion,
        room.Players.ToList(),
        room.Answers.ToList(),
        room.CurrentDeadline,
        room.GetScoreboard());
}