namespace FinalsWeek.Core.Tests;

using FinalsWeek.Core;
using Xunit;

public class ScoreCalculatorTests
{
    private static readonly DateTimeOffset StartTime = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Calculate_CorrectAtZeroSecondsWithNoStreak_Returns100Points()
    {
        Question question = CreateQuestion(correctIndex: 2);
        PlayerAnswer answer = CreateAnswer(optionIndex: 2, answeredAtUtc: StartTime);

        AnswerScore score = ScoreCalculator.Calculate(answer, question, StartTime, timeLimitSeconds: 20, currentStreak: 0);

        Assert.True(score.IsCorrect);
        Assert.Equal(100, score.Points);
    }

    [Fact]
    public void Calculate_WrongOption_ReturnsZeroPointsAndIncorrect()
    {
        Question question = CreateQuestion(correctIndex: 1);
        PlayerAnswer answer = CreateAnswer(optionIndex: 0, answeredAtUtc: StartTime);

        AnswerScore score = ScoreCalculator.Calculate(answer, question, StartTime, timeLimitSeconds: 20, currentStreak: 5);

        Assert.False(score.IsCorrect);
        Assert.Equal(0, score.Points);
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(10, 75)]
    [InlineData(20, 50)]
    [InlineData(35, 50)]
    public void Calculate_SpeedFactor_ScalesLinearlyAndClampsAtFloor(int elapsedSeconds, int expectedPoints)
    {
        Question question = CreateQuestion(correctIndex: 0);
        PlayerAnswer answer = CreateAnswer(optionIndex: 0, answeredAtUtc: StartTime.AddSeconds(elapsedSeconds));

        AnswerScore score = ScoreCalculator.Calculate(answer, question, StartTime, timeLimitSeconds: 20, currentStreak: 0);

        Assert.True(score.IsCorrect);
        Assert.Equal(expectedPoints, score.Points);
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(1, 110)]
    [InlineData(3, 130)]
    [InlineData(5, 150)]
    [InlineData(9, 150)]
    [InlineData(-2, 100)]
    public void Calculate_StreakMultiplier_AppliesBonusAndCapsAtOnePointFive(int streak, int expectedPoints)
    {
        Question question = CreateQuestion(correctIndex: 0);
        PlayerAnswer answer = CreateAnswer(optionIndex: 0, answeredAtUtc: StartTime);

        AnswerScore score = ScoreCalculator.Calculate(answer, question, StartTime, timeLimitSeconds: 20, currentStreak: streak);

        Assert.Equal(expectedPoints, score.Points);
    }

    [Fact]
    public void Calculate_MidpointFraction_RoundsAwayFromZero()
    {
        Question question = CreateQuestion(correctIndex: 0);
        PlayerAnswer answer = CreateAnswer(optionIndex: 0, answeredAtUtc: StartTime.AddSeconds(10));

        AnswerScore score = ScoreCalculator.Calculate(answer, question, StartTime, timeLimitSeconds: 20, currentStreak: 1);

        Assert.Equal(83, score.Points);
    }

    [Fact]
    public void Calculate_NullQuestionStartedAt_UsesMaxSpeedFactor()
    {
        Question question = CreateQuestion(correctIndex: 0);
        PlayerAnswer answer = CreateAnswer(optionIndex: 0, answeredAtUtc: StartTime);

        AnswerScore score = ScoreCalculator.Calculate(answer, question, questionStartedAt: null, timeLimitSeconds: 20, currentStreak: 0);

        Assert.Equal(100, score.Points);
    }

    [Fact]
    public void Calculate_NonPositiveTimeLimit_UsesMinSpeedFactor()
    {
        Question question = CreateQuestion(correctIndex: 0);
        PlayerAnswer answer = CreateAnswer(optionIndex: 0, answeredAtUtc: StartTime);

        AnswerScore score = ScoreCalculator.Calculate(answer, question, StartTime, timeLimitSeconds: 0, currentStreak: 0);

        Assert.Equal(50, score.Points);
    }

    [Fact]
    public void Calculate_NullArguments_ThrowsArgumentNullException()
    {
        Question question = CreateQuestion(correctIndex: 0);
        PlayerAnswer answer = CreateAnswer(optionIndex: 0, answeredAtUtc: StartTime);

        Assert.Throws<ArgumentNullException>(() => ScoreCalculator.Calculate(null!, question, StartTime, 20, 0));
        Assert.Throws<ArgumentNullException>(() => ScoreCalculator.Calculate(answer, null!, StartTime, 20, 0));
    }

    private static Question CreateQuestion(int correctIndex) =>
        new("Sample prompt?", ["A", "B", "C", "D"], correctIndex);

    private static PlayerAnswer CreateAnswer(int optionIndex, DateTimeOffset answeredAtUtc) =>
        new(Guid.NewGuid(), QuestionIndex: 0, OptionIndex: optionIndex, AnsweredAtUtc: answeredAtUtc);
}