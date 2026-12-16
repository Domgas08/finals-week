namespace FinalsWeek.Core.Tests;

using FinalsWeek.Core;
using FinalsWeek.Core.Exceptions;
using Xunit;

public class LiveRoomAnswerTests
{
    private const string HostToken = "host-secret";
    private const string Code = "ABC123";

    private static readonly RoomSettings DefaultSettings = new(
        TimeLimitSeconds: 30,
        Shuffle: false,
        AllowLateJoin: false,
        MaxPlayers: 10);

    private static void AdvanceToNextQuestion(LiveRoom room, DateTimeOffset now)
    {
        room.Next(HostToken, now);
        room.Next(HostToken, now);
        room.Next(HostToken, now);
    }

    [Fact]
    public void SubmitAnswer_ValidOptionDuringInProgress_RecordsAnswerWithGivenTime()
    {
        var room = CreateRoom();
        var player = room.Join("Ona");
        room.Start(HostToken, Now);

        var before = DateTimeOffset.UtcNow;
        var answer = room.SubmitAnswer(player.Id, optionIndex: 2, Now);

        Assert.Equal(player.Id, answer.PlayerId);
        Assert.Equal(0, answer.QuestionIndex);
        Assert.Equal(2, answer.OptionIndex);
        Assert.Equal(Now, answer.AnsweredAtUtc);
        Assert.Single(room.Answers);
        Assert.Same(answer, room.Answers[0]);
    }

    [Fact]
    public void SubmitAnswer_SamePlayerTwiceOnSameQuestion_ThrowsAlreadyAnsweredException()
    {
        var room = CreateRoom();
        var player = room.Join("Ona");
        room.Start(HostToken, Now);
        room.SubmitAnswer(player.Id, optionIndex: 1, Now);

        Assert.Throws<AlreadyAnsweredException>(() =>
            room.SubmitAnswer(player.Id, optionIndex: 3, Now));

        Assert.Single(room.Answers);
    }

    [Fact]
    public void SubmitAnswer_SamePlayerOnNextQuestion_Succeeds()
    {
        var room = CreateRoom(questionCount: 2);
        var player = room.Join("Ona");
        room.Start(HostToken, Now);

        var firstAnswer = room.SubmitAnswer(player.Id, optionIndex: 0, Now);
        AdvanceToNextQuestion(room, Now);
        var secondAnswer = room.SubmitAnswer(player.Id, optionIndex: 2, Now);

        Assert.Equal(0, firstAnswer.QuestionIndex);
        Assert.Equal(0, firstAnswer.OptionIndex);
        Assert.Equal(1, secondAnswer.QuestionIndex);
        Assert.Equal(2, secondAnswer.OptionIndex);
        Assert.Equal(2, room.Answers.Count);
    }

    [Fact]
    public void SubmitAnswer_MultiplePlayersOnSameQuestion_RecordsAllAnswers()
    {
        var room = CreateRoom();
        var ona = room.Join("Ona");
        var jonas = room.Join("Jonas");
        room.Start(HostToken, Now);

        var onaAnswer = room.SubmitAnswer(ona.Id, optionIndex: 0, Now);
        var jonasAnswer = room.SubmitAnswer(jonas.Id, optionIndex: 1, Now);

        Assert.Equal(2, room.Answers.Count);
        Assert.Contains(onaAnswer, room.Answers);
        Assert.Contains(jonasAnswer, room.Answers);
    }

    [Fact]
    public void SubmitAnswer_RoomInLobby_ThrowsInvalidRoomStateException()
    {
        var room = CreateRoom();
        var player = room.Join("Ona");

        var ex = Assert.Throws<InvalidRoomStateException>(() =>
            room.SubmitAnswer(player.Id, optionIndex: 0, Now));

        Assert.Equal(Code, ex.RoomCode);
        Assert.Equal(RoomState.Lobby, room.State);
        Assert.Empty(room.Answers);
    }

    [Fact]
    public void SubmitAnswer_RoomFinished_ThrowsInvalidRoomStateException()
    {
        var room = CreateRoom();
        var player = room.Join("Ona");
        room.Start(HostToken, Now);
        room.End(HostToken);

        var ex = Assert.Throws<InvalidRoomStateException>(() =>
            room.SubmitAnswer(player.Id, optionIndex: 0, Now));

        Assert.Equal(Code, ex.RoomCode);
        Assert.Equal(RoomState.Finished, room.State);
        Assert.Empty(room.Answers);
    }

    [Fact]
    public void SubmitAnswer_UnknownPlayerId_ThrowsPlayerNotInRoomException()
    {
        var room = CreateRoom();
        room.Join("Ona");
        room.Start(HostToken, Now);

        var ex = Assert.Throws<PlayerNotInRoomException>(() =>
            room.SubmitAnswer(Guid.NewGuid(), optionIndex: 0, Now));

        Assert.Equal(Code, ex.RoomCode);
        Assert.Empty(room.Answers);
    }

    [Fact]
    public void SubmitAnswer_EmptyPlayerId_ThrowsPlayerNotInRoomException()
    {
        var room = CreateRoom();
        room.Start(HostToken, Now);

        var ex = Assert.Throws<PlayerNotInRoomException>(() =>
            room.SubmitAnswer(Guid.Empty, optionIndex: 0, Now));

        Assert.Equal(Code, ex.RoomCode);
        Assert.Empty(room.Answers);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    [InlineData(99)]
    public void SubmitAnswer_OutOfRangeOptionIndex_ThrowsArgumentOutOfRangeException(int optionIndex)
    {
        var room = CreateRoom();
        var player = room.Join("Ona");
        room.Start(HostToken, Now);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            room.SubmitAnswer(player.Id, optionIndex, Now));

        Assert.Empty(room.Answers);
    }

    private static Question CreateQuestion(int number = 1) =>
        new($"Question {number}?", ["A", "B", "C", "D"], correctIndex: 0);

    private static List<Question> CreateQuestions(int count) =>
        Enumerable.Range(1, count).Select(CreateQuestion).ToList();

    private static LiveRoom CreateRoom(
        RoomSettings? settings = null,
        int questionCount = 3) =>
        new(Code, Guid.NewGuid(), HostToken, settings ?? DefaultSettings, CreateQuestions(questionCount));

    private static readonly DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
}