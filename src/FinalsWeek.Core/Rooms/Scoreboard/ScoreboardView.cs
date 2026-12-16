namespace FinalsWeek.Core;

public sealed record ScoreboardView(
    int QuestionIndex,
    IReadOnlyList<ScoreboardEntry> Entries)
{
    public static ScoreboardView Empty(int questionIndex)
        => new(questionIndex, []);
}