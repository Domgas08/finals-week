namespace FinalsWeek.Application;

using FinalsWeek.Core;

public record RoomSnapshot(
    string Code,
    RoomState State,
    int CurrentQuestionIndex,
    int QuestionCount,
    Question? CurrentQuestion,
    IReadOnlyList<RoomPlayer> Players,
    IReadOnlyList<PlayerAnswer> Answers,
    DateTimeOffset? Deadline,
    ScoreboardView ViewPartial,
    ScoreboardFinalView ViewFinal)
{
    public static RoomSnapshot From(LiveRoom room) => new RoomSnapshot(
            room.Code,
            room.State,
            room.CurrentQuestionIndex,
            room.Questions.Count,
            room.CurrentQuestion,
            room.Players.ToList(),
            room.Answers.ToList(),
            room.CurrentDeadline,
            room.Scoreboard.GetCurrentQuestionView(),
            room.Scoreboard.GetFinalView());
}