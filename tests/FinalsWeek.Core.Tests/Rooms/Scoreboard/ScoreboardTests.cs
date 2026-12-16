namespace FinalsWeek.Core.Tests;

using FinalsWeek.Core;
using Xunit;

public class ScoreboardTests
{
    private const string HostToken = "host-token";
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void LobbyRoomWithNoPlayers_ReturnsEmptyViews()
    {
        var questions = new List<Question>
        {
            new("Question 1?", ["A", "B", "C", "D"], correctIndex: 0),
        };
        var settings = new RoomSettings(TimeLimitSeconds: 20, Shuffle: false, AllowLateJoin: false, MaxPlayers: 4);
        var room = new LiveRoom("ABCD", Guid.NewGuid(), HostToken, settings, questions);

        Assert.Empty(room.Scoreboard.Scores);
        Assert.Equal(-1, room.Scoreboard.GetCurrentQuestionView().QuestionIndex);
        Assert.Empty(room.Scoreboard.GetCurrentQuestionView().Entries);
        Assert.Empty(room.Scoreboard.GetFinalView().Entries);
    }

    [Fact]
    public void RecordAnswer_OutOfRangeQuestionIndex_IsIgnored()
    {
        LiveRoom room = CreateStartedRoom(questionCount: 1, timeLimitSeconds: 20, BaseTime, "Alice");
        Guid aliceId = room.Players[0].Id;

        room.Scoreboard.RecordAnswer(new PlayerAnswer(aliceId, -1, 0, BaseTime));
        room.Scoreboard.RecordAnswer(new PlayerAnswer(aliceId, 1, 0, BaseTime));

        Assert.Empty(room.Scoreboard.Scores);
    }

    [Fact]
    public void GetCurrentQuestionView_RanksByPointsThenAnsweredThenName()
    {
        LiveRoom room = CreateStartedRoom(questionCount: 2, timeLimitSeconds: 20, BaseTime, "Zoe", "alice", "Bob", "Charlie");
        RoomPlayer zoe = room.Players.Single(p => p.DisplayName == "Zoe");
        RoomPlayer alice = room.Players.Single(p => p.DisplayName == "alice");
        RoomPlayer bob = room.Players.Single(p => p.DisplayName == "Bob");

        DateTimeOffset started = room.QuestionStartedAt!.Value;
        int correct = room.CurrentQuestion!.CorrectIndex;
        int wrong = (correct + 1) % 4;

        room.SubmitAnswer(zoe.Id, correct, started.AddSeconds(2));
        room.SubmitAnswer(alice.Id, correct, started.AddSeconds(10));
        room.SubmitAnswer(bob.Id, wrong, started.AddSeconds(1));

        ScoreboardView view = room.Scoreboard.GetCurrentQuestionView();

        Assert.Equal(0, view.QuestionIndex);
        Assert.Collection(
            view.Entries,
            e =>
            {
                Assert.Equal(1, e.Rank);
                Assert.Equal("Zoe", e.DisplayName);
                Assert.True(e.IsCorrect);
                Assert.True(e.HasAnswered);
                Assert.True(e.Points > 80);
            },
            e =>
            {
                Assert.Equal(2, e.Rank);
                Assert.Equal("alice", e.DisplayName);
                Assert.True(e.IsCorrect);
                Assert.True(e.HasAnswered);
                Assert.Equal(75, e.Points);
            },
            e =>
            {
                Assert.Equal(3, e.Rank);
                Assert.Equal("Bob", e.DisplayName);
                Assert.False(e.IsCorrect);
                Assert.True(e.HasAnswered);
                Assert.Equal(0, e.Points);
            },
            e =>
            {
                Assert.Equal(4, e.Rank);
                Assert.Equal("Charlie", e.DisplayName);
                Assert.False(e.IsCorrect);
                Assert.False(e.HasAnswered);
                Assert.Equal(0, e.Points);
            });
    }

    [Fact]
    public void RecordAnswer_ConsecutiveCorrectAnswers_ApplyStreakBonusAndResetOnMiss()
    {
        LiveRoom room = CreateStartedRoom(questionCount: 4, timeLimitSeconds: 20, BaseTime, "Alice");
        Guid aliceId = room.Players[0].Id;

        room.SubmitAnswer(aliceId, room.CurrentQuestion!.CorrectIndex, room.QuestionStartedAt!.Value);
        Assert.Equal(1, room.Scoreboard.GetStreak(aliceId, 0));

        AdvanceToNextQuestion(room, BaseTime.AddSeconds(20));
        room.SubmitAnswer(aliceId, room.CurrentQuestion!.CorrectIndex, room.QuestionStartedAt!.Value);
        Assert.Equal(2, room.Scoreboard.GetStreak(aliceId, 1));

        AdvanceToNextQuestion(room, BaseTime.AddSeconds(40));
        Assert.Equal(0, room.Scoreboard.GetStreak(aliceId, 2));

        AdvanceToNextQuestion(room, BaseTime.AddSeconds(60));
        room.SubmitAnswer(aliceId, room.CurrentQuestion!.CorrectIndex, room.QuestionStartedAt!.Value);
        Assert.Equal(1, room.Scoreboard.GetStreak(aliceId, 3));

        List<int> pointsByQuestion = room.Scoreboard.Scores
            .OrderBy(s => s.QuestionIndex)
            .Select(s => s.Points)
            .ToList();

        Assert.Equal([100, 110, 100], pointsByQuestion);
    }

    [Fact]
    public void RecordAnswer_DuplicatePlayerAndQuestion_ReplacesPreviousScore()
    {
        LiveRoom room = CreateStartedRoom(questionCount: 1, timeLimitSeconds: 20, BaseTime, "Alice");
        Guid aliceId = room.Players[0].Id;
        int correct = room.CurrentQuestion!.CorrectIndex;
        int wrong = (correct + 1) % 4;
        DateTimeOffset started = room.QuestionStartedAt!.Value;

        room.Scoreboard.RecordAnswer(new PlayerAnswer(aliceId, 0, wrong, started.AddSeconds(1)));
        room.Scoreboard.RecordAnswer(new PlayerAnswer(aliceId, 0, correct, started));

        Assert.Single(room.Scoreboard.Scores);
        Assert.Equal(100, room.Scoreboard.Scores[0].Points);
        Assert.True(room.Scoreboard.Scores[0].IsCorrect);
    }

    [Fact]
    public void GetStreak_WhenQuestionSkippedWithoutAnswer_ReturnsZero()
    {
        LiveRoom room = CreateStartedRoom(questionCount: 2, timeLimitSeconds: 10, BaseTime, "Alice");
        Guid aliceId = room.Players[0].Id;

        room.SubmitAnswer(aliceId, room.CurrentQuestion!.CorrectIndex, BaseTime);
        Assert.Equal(1, room.Scoreboard.GetStreak(aliceId, 0));

        AdvanceToNextQuestion(room, BaseTime.AddSeconds(15));

        Assert.Equal(0, room.Scoreboard.GetStreak(aliceId, 1));
    }

    [Fact]
    public void GetFinalView_AggregatesTotalsAndBreaksTiesCleanly()
    {
        LiveRoom room = CreateStartedRoom(questionCount: 2, timeLimitSeconds: 20, BaseTime, "Alice", "Bob", "Charlie");
        Guid aliceId = room.Players.Single(p => p.DisplayName == "Alice").Id;
        Guid bobId = room.Players.Single(p => p.DisplayName == "Bob").Id;
        Guid charlieId = room.Players.Single(p => p.DisplayName == "Charlie").Id;

        int q0Correct = room.CurrentQuestion!.CorrectIndex;
        DateTimeOffset q0Start = room.QuestionStartedAt!.Value;
        room.SubmitAnswer(aliceId, q0Correct, q0Start);
        room.SubmitAnswer(bobId, q0Correct, q0Start);

        AdvanceToNextQuestion(room, q0Start.AddSeconds(20));
        int q1Correct = room.CurrentQuestion!.CorrectIndex;
        int q1Wrong = (q1Correct + 1) % 4;
        DateTimeOffset q1Start = room.QuestionStartedAt!.Value;
        room.SubmitAnswer(aliceId, q1Wrong, q1Start);
        room.SubmitAnswer(charlieId, q1Correct, q1Start);

        ScoreboardFinalView finalView = room.Scoreboard.GetFinalView();

        Assert.Collection(
            finalView.Entries,
            e =>
            {
                Assert.Equal(1, e.Rank);
                Assert.Equal("Alice", e.DisplayName);
                Assert.Equal(100, e.TotalPoints);
                Assert.Equal(1, e.CorrectCount);
                Assert.Equal(2, e.AnsweredCount);
            },
            e =>
            {
                Assert.Equal(2, e.Rank);
                Assert.Equal("Bob", e.DisplayName);
                Assert.Equal(100, e.TotalPoints);
                Assert.Equal(1, e.CorrectCount);
                Assert.Equal(1, e.AnsweredCount);
            },
            e =>
            {
                Assert.Equal(3, e.Rank);
                Assert.Equal("Charlie", e.DisplayName);
                Assert.Equal(100, e.TotalPoints);
                Assert.Equal(1, e.CorrectCount);
                Assert.Equal(1, e.AnsweredCount);
            });
    }

    private static void AdvanceToNextQuestion(LiveRoom room, DateTimeOffset nextStartTime)
    {
        if (room.Phase == QuestionPhase.Answering)
        {
            room.Next(HostToken, nextStartTime);
        }

        if (room.Phase == QuestionPhase.Reveal)
        {
            room.Next(HostToken, nextStartTime);
        }

        room.Next(HostToken, nextStartTime);
    }

    private static LiveRoom CreateStartedRoom(
        int questionCount,
        int timeLimitSeconds,
        DateTimeOffset startTime,
        params string[] playerNames)
    {
        List<Question> questions = Enumerable.Range(0, questionCount)
            .Select(i => new Question($"Question {i + 1}?", ["A", "B", "C", "D"], correctIndex: i % 4))
            .ToList();

        var settings = new RoomSettings(
            TimeLimitSeconds: timeLimitSeconds,
            Shuffle: false,
            AllowLateJoin: false,
            MaxPlayers: Math.Max(4, playerNames.Length));

        var room = new LiveRoom("ABCD", Guid.NewGuid(), HostToken, settings, questions);
        foreach (string name in playerNames)
        {
            room.Join(name);
        }

        room.Start(HostToken, startTime);
        return room;
    }
}