namespace FinalsWeek.Core;

// Score = base points × speed factor × streak multiplier × partial credit
// - Base points: 100 when correct, 0 when incorrect.
// - Speed factor: linear drop from 1.0 (at 0s) to 0.5 floor at/after timeLimitSeconds.
// - Streak multiplier: 1.0 + 0.10 per consecutive prior right answer, capped at 1.5; resets on wrong/skipped.
// - Partial credit: 1.0 for single-choice correct answer, 0.0 when incorrect.
public static class ScoreCalculator
{
    private const int BasePoints = 100;
    private const double MinSpeedFactor = 0.5;
    private const double MaxSpeedFactor = 1.0;
    private const double StreakStep = 0.1;
    private const double MaxStreakMultiplier = 1.5;

    public static AnswerScore Calculate(
        PlayerAnswer answer,
        Question question,
        DateTimeOffset? questionStartedAt,
        int timeLimitSeconds,
        int currentStreak)
    {
        ArgumentNullException.ThrowIfNull(answer);
        ArgumentNullException.ThrowIfNull(question);

        double partialCredit = PartialCredit(question, answer.OptionIndex);
        if (partialCredit == 0.0)
        {
            return new AnswerScore(answer.PlayerId, answer.QuestionIndex, 0, IsCorrect: false);
        }

        TimeSpan elapsed = questionStartedAt is { } started
            ? answer.AnsweredAtUtc - started
            : TimeSpan.Zero;

        double speedFactor = SpeedFactor(elapsed, timeLimitSeconds);
        double streakMultiplier = StreakMultiplier(currentStreak);
        double raw = BasePoints * speedFactor * streakMultiplier * partialCredit;
        int points = (int)Math.Round(raw, MidpointRounding.AwayFromZero);

        return new AnswerScore(answer.PlayerId, answer.QuestionIndex, points, IsCorrect: true);
    }

    private static double SpeedFactor(TimeSpan elapsed, int timeLimitSeconds)
    {
        if (timeLimitSeconds <= 0)
        {
            return MinSpeedFactor;
        }

        double ratio = Math.Max(0.0, elapsed.TotalSeconds) / timeLimitSeconds;
        double factor = MaxSpeedFactor - ((MaxSpeedFactor - MinSpeedFactor) * ratio);
        return Math.Clamp(factor, MinSpeedFactor, MaxSpeedFactor);
    }

    private static double StreakMultiplier(int streak) =>
        Math.Min(MaxStreakMultiplier, 1.0 + (StreakStep * Math.Max(0, streak)));

    private static double PartialCredit(Question question, int optionIndex) =>
        optionIndex == question.CorrectIndex ? 1.0 : 0.0;
}