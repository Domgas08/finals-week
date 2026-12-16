namespace FinalsWeek.Core;

public sealed record ScoreboardEntry(
    int Rank,
    Guid PlayerId,
    string DisplayName,
    int Points,
    bool IsCorrect,
    bool HasAnswered);