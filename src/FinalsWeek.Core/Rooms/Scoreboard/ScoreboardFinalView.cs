namespace FinalsWeek.Core;

public sealed record ScoreboardFinalView(
    IReadOnlyList<ScoreboardFinalEntry> Entries)
{
    public static ScoreboardFinalView Empty() =>
        new([]);
}