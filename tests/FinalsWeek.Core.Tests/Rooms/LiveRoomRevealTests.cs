namespace FinalsWeek.Core.Tests;

using FinalsWeek.Core;
using FinalsWeek.Core.Exceptions;
using Xunit;

public class LiveRoomRevealTests
{
    private const string HostToken = "host-secret";
    private const string Code = "ABC123";

    private static readonly DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private static readonly RoomSettings DefaultSettings = new(
        TimeLimitSeconds: 30,
        Shuffle: false,
        AllowLateJoin: false,
        MaxPlayers: 10);

    [Fact]
    public void Start_BeginsInAnsweringPhase()
    {
        var room = CreateStartedRoom();

        Assert.Equal(QuestionPhase.Answering, room.Phase);
    }

    [Fact]
    public void Next_DuringAnswering_MovesToReveal()
    {
        var room = CreateStartedRoom();

        room.Next(HostToken, Now);

        Assert.Equal(QuestionPhase.Reveal, room.Phase);
        Assert.Equal(0, room.CurrentQuestionIndex);
        Assert.NotNull(room.CurrentQuestion);
    }

    [Fact]
    public void Next_DuringReveal_MovesToScoreboard()
    {
        var room = CreateStartedRoom();

        room.Next(HostToken, Now);
        room.Next(HostToken, Now);

        Assert.Equal(QuestionPhase.Scoreboard, room.Phase);
        Assert.Equal(0, room.CurrentQuestionIndex);
    }

    [Fact]
    public void Next_DuringScoreboard_StartsNextQuestionInAnsweringPhase()
    {
        var room = CreateStartedRoom();
        var later = Now.AddSeconds(40);

        room.Next(HostToken, Now);
        room.Next(HostToken, Now);
        room.Next(HostToken, later);

        Assert.Equal(QuestionPhase.Answering, room.Phase);
        Assert.Equal(1, room.CurrentQuestionIndex);
        Assert.Equal(later, room.QuestionStartedAt);
    }

    [Fact]
    public void Next_DuringScoreboardOnLastQuestion_FinishesRoom()
    {
        var room = CreateStartedRoom(questionCount: 1);

        room.Next(HostToken, Now);
        room.Next(HostToken, Now);
        room.Next(HostToken, Now);

        Assert.Equal(RoomState.Finished, room.State);
    }

    [Fact]
    public void RevealIfTimeUp_BeforeDeadline_DoesNothing()
    {
        var room = CreateStartedRoom();

        var revealed = room.RevealIfTimeUp(Now.AddSeconds(10));

        Assert.False(revealed);
        Assert.Equal(QuestionPhase.Answering, room.Phase);
    }

    [Fact]
    public void RevealIfTimeUp_AtDeadline_Reveals()
    {
        var room = CreateStartedRoom();

        var revealed = room.RevealIfTimeUp(Now.AddSeconds(DefaultSettings.TimeLimitSeconds));

        Assert.True(revealed);
        Assert.Equal(QuestionPhase.Reveal, room.Phase);
    }

    [Fact]
    public void RevealIfTimeUp_CalledTwice_SecondCallDoesNothing()
    {
        var room = CreateStartedRoom();
        var afterDeadline = Now.AddSeconds(31);

        room.RevealIfTimeUp(afterDeadline);
        var revealedAgain = room.RevealIfTimeUp(afterDeadline);

        Assert.False(revealedAgain);
        Assert.Equal(QuestionPhase.Reveal, room.Phase);
    }

    [Fact]
    public void RevealIfTimeUp_BeforeStart_DoesNothing()
    {
        var room = CreateRoom();
        room.Join("Ona");

        var revealed = room.RevealIfTimeUp(Now.AddHours(1));

        Assert.False(revealed);
        Assert.Equal(RoomState.Lobby, room.State);
    }

    [Fact]
    public void SubmitAnswer_DuringReveal_Throws()
    {
        var room = CreateRoom();
        var player = room.Join("Ona");
        room.Start(HostToken, Now);
        room.Next(HostToken, Now);

        Assert.Throws<InvalidRoomStateException>(() =>
            room.SubmitAnswer(player.Id, optionIndex: 0, Now.AddSeconds(5)));

        Assert.Empty(room.Answers);
    }

    [Fact]
    public void SubmitAnswer_DuringScoreboard_Throws()
    {
        var room = CreateRoom();
        var player = room.Join("Ona");
        room.Start(HostToken, Now);
        room.Next(HostToken, Now);
        room.Next(HostToken, Now);

        Assert.Throws<InvalidRoomStateException>(() =>
            room.SubmitAnswer(player.Id, optionIndex: 0, Now.AddSeconds(5)));
    }

    [Fact]
    public void GetScoreboard_OrdersByPointsDescending()
    {
        var room = CreateRoom();
        var ona = room.Join("Ona");
        var zita = room.Join("Zita");
        room.Start(HostToken, Now);

        room.SubmitAnswer(ona.Id, optionIndex: 1, Now.AddSeconds(1));
        room.SubmitAnswer(zita.Id, optionIndex: 0, Now.AddSeconds(2));

        var scoreboard = room.GetScoreboard();

        Assert.Equal(2, scoreboard.Count);
        Assert.Equal("Zita", scoreboard[0].DisplayName);
        Assert.Equal(100, scoreboard[0].Points);
        Assert.Equal("Ona", scoreboard[1].DisplayName);
        Assert.Equal(0, scoreboard[1].Points);
    }

    [Fact]
    public void GetScoreboard_EqualPoints_OrdersByName()
    {
        var room = CreateRoom();
        room.Join("Zita");
        room.Join("Ona");
        room.Start(HostToken, Now);

        var scoreboard = room.GetScoreboard();

        Assert.Equal(["Ona", "Zita"], scoreboard.Select(s => s.DisplayName));
    }

    [Fact]
    public void GetScoreboard_AddsPointsAcrossQuestions()
    {
        var room = CreateRoom(questionCount: 2);
        var ona = room.Join("Ona");
        room.Start(HostToken, Now);

        room.SubmitAnswer(ona.Id, optionIndex: 0, Now.AddSeconds(1));
        AdvanceToNextQuestion(room, Now.AddSeconds(10));
        room.SubmitAnswer(ona.Id, optionIndex: 0, Now.AddSeconds(11));

        var score = Assert.Single(room.GetScoreboard());
        Assert.Equal(ona.Id, score.PlayerId);
        Assert.Equal(200, score.Points);
    }

    [Fact]
    public void GetScoreboard_PlayerWhoNeverAnswered_HasZeroPoints()
    {
        var room = CreateRoom();
        room.Join("Ona");
        room.Start(HostToken, Now);

        var score = Assert.Single(room.GetScoreboard());
        Assert.Equal(0, score.Points);
    }

    private static void AdvanceToNextQuestion(LiveRoom room, DateTimeOffset now)
    {
        room.Next(HostToken, now);
        room.Next(HostToken, now);
        room.Next(HostToken, now);
    }

    private static Question CreateQuestion(int number = 1) =>
        new($"Question {number}?", ["A", "B", "C", "D"], correctIndex: 0);

    private static List<Question> CreateQuestions(int count) =>
        Enumerable.Range(1, count).Select(CreateQuestion).ToList();

    private static LiveRoom CreateRoom(int questionCount = 3) =>
        new(Code, Guid.NewGuid(), HostToken, DefaultSettings, CreateQuestions(questionCount));

    private static LiveRoom CreateStartedRoom(int questionCount = 3)
    {
        var room = CreateRoom(questionCount);
        room.Join("Ona");
        room.Start(HostToken, Now);
        return room;
    }
}
