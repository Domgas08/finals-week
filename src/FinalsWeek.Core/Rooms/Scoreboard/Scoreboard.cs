namespace FinalsWeek.Core;

public sealed class Scoreboard
{
    private readonly List<AnswerScore> scores = [];
    private readonly LiveRoom room;

    public IReadOnlyList<AnswerScore> Scores => scores.AsReadOnly();

    public Scoreboard(LiveRoom liveRoom)
    {
        ArgumentNullException.ThrowIfNull(liveRoom);
        room = liveRoom;
    }

    public void RecordAnswer(PlayerAnswer answer)
    {
        ArgumentNullException.ThrowIfNull(answer);

        if (answer.QuestionIndex < 0 || answer.QuestionIndex >= room.Questions.Count)
        {
            return;
        }

        Question question = room.Questions[answer.QuestionIndex];
        int streakBeforeThis = answer.QuestionIndex > 0
            ? GetStreak(answer.PlayerId, answer.QuestionIndex - 1)
            : 0;

        AnswerScore score = ScoreCalculator.Calculate(
            answer,
            question,
            room.QuestionStartedAt,
            room.Settings.TimeLimitSeconds,
            streakBeforeThis);

        scores.RemoveAll(s => s.PlayerId == score.PlayerId && s.QuestionIndex == score.QuestionIndex);
        scores.Add(score);
    }

    public int GetStreak(Guid playerId, int upToQuestionIndex)
    {
        if (upToQuestionIndex < 0)
        {
            return 0;
        }

        Dictionary<int, AnswerScore> byQuestion = scores
            .Where(s => s.PlayerId == playerId && s.QuestionIndex <= upToQuestionIndex)
            .ToDictionary(s => s.QuestionIndex);

        int streak = 0;
        for (int index = upToQuestionIndex; index >= 0; index--)
        {
            if (byQuestion.TryGetValue(index, out AnswerScore? entry) && entry.IsCorrect)
            {
                streak++;
            }
            else
            {
                break;
            }
        }

        return streak;
    }

    public ScoreboardView GetCurrentQuestionView()
    {
        if (room.CurrentQuestionIndex < 0)
        {
            return ScoreboardView.Empty(room.CurrentQuestionIndex);
        }

        int questionIndex = room.CurrentQuestionIndex;
        Dictionary<Guid, AnswerScore> questionScores = scores
            .Where(s => s.QuestionIndex == questionIndex)
            .ToDictionary(s => s.PlayerId);

        List<ScoreboardEntry> entries = room.Players
            .Select(player =>
            {
                questionScores.TryGetValue(player.Id, out AnswerScore? entry);

                return new
                {
                    Player = player,
                    Points = entry?.Points ?? 0,
                    IsCorrect = entry?.IsCorrect ?? false,
                    HasAnswered = entry is not null,
                };
            })
            .OrderByDescending(x => x.Points)
            .ThenByDescending(x => x.HasAnswered)
            .ThenByDescending(x => x.IsCorrect)
            .ThenBy(x => x.Player.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select((x, idx) => new ScoreboardEntry(
                Rank: idx + 1,
                PlayerId: x.Player.Id,
                DisplayName: x.Player.DisplayName,
                Points: x.Points,
                IsCorrect: x.IsCorrect,
                HasAnswered: x.HasAnswered))
            .ToList();

        return new ScoreboardView(questionIndex, entries);
    }

    public ScoreboardFinalView GetFinalView()
    {
        if (room.Players.Count == 0)
        {
            return ScoreboardFinalView.Empty();
        }

        Dictionary<Guid, List<AnswerScore>> scoresByPlayer = scores
            .GroupBy(s => s.PlayerId)
            .ToDictionary(g => g.Key, g => g.ToList());

        List<ScoreboardFinalEntry> entries = room.Players
            .Select(player =>
            {
                scoresByPlayer.TryGetValue(player.Id, out List<AnswerScore>? playerScores);
                int totalPoints = playerScores?.Sum(s => s.Points) ?? 0;
                int correctCount = playerScores?.Count(s => s.IsCorrect) ?? 0;
                int answeredCount = playerScores?.Count ?? 0;

                return new
                {
                    Player = player,
                    TotalPoints = totalPoints,
                    CorrectCount = correctCount,
                    AnsweredCount = answeredCount,
                };
            })
            .OrderByDescending(x => x.TotalPoints)
            .ThenByDescending(x => x.CorrectCount)
            .ThenByDescending(x => x.AnsweredCount)
            .ThenBy(x => x.Player.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select((x, idx) => new ScoreboardFinalEntry(
                Rank: idx + 1,
                PlayerId: x.Player.Id,
                DisplayName: x.Player.DisplayName,
                TotalPoints: x.TotalPoints,
                CorrectCount: x.CorrectCount,
                AnsweredCount: x.AnsweredCount))
            .ToList();

        return new ScoreboardFinalView(entries);
    }
}