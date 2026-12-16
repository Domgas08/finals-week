namespace FinalsWeek.Core;

public sealed record ScoreboardFinalEntry(
    int Rank,
    Guid PlayerId,
    string DisplayName,
    int TotalPoints,
    int CorrectCount,
    int AnsweredCount);