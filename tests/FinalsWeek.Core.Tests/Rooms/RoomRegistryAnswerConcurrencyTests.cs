namespace FinalsWeek.Application.Tests;

using System.Collections.Concurrent;
using FinalsWeek.Application;
using FinalsWeek.Core;
using FinalsWeek.Core.Exceptions;
using FinalsWeek.Core.Tests;
using Xunit;

public class RoomRegistryAnswerConcurrencyTests
{
    private static readonly RoomSettings DefaultSettings = new(
        TimeLimitSeconds: 30,
        Shuffle: false,
        AllowLateJoin: true,
        MaxPlayers: 100);

    [Fact]
    public async Task SubmitAnswer_ManyPlayersConcurrently_RecordsEveryPlayerAnswerSafely()
    {
        const int playerCount = 32;
        var registry = TestRooms.CreateRegistry();
        var created = CreateStartedRoom(registry, DefaultSettings with { MaxPlayers = playerCount }, questionCount: 2);

        var players = Enumerable.Range(1, playerCount)
            .Select(i => registry.Join(created.Code, $"Player {i}"))
            .ToList();

        var before = DateTimeOffset.UtcNow;
        using var startGate = new Barrier(playerCount);

        var tasks = players.Select((player, idx) => Task.Run(() =>
        {
            startGate.SignalAndWait();
            return registry.SubmitAnswer(created.Code, player.Id, idx % 4);
        })).ToArray();

        PlayerAnswer[] results = await Task.WhenAll(tasks);
        var after = DateTimeOffset.UtcNow;

        var snapshot = registry.GetSnapshot(created.Code);

        Assert.Equal(playerCount, results.Length);
        Assert.Equal(playerCount, snapshot.Answers.Count);
        Assert.Equal(playerCount, snapshot.Answers.Select(a => a.PlayerId).Distinct().Count());
        Assert.All(snapshot.Answers, answer =>
        {
            Assert.Equal(0, answer.QuestionIndex);
            Assert.InRange(answer.AnsweredAtUtc, before, after);
        });
    }

    [Fact]
    public async Task SubmitAnswer_SamePlayerConcurrentRace_AllowsOnlyOneAnswerAndRejectsDuplicates()
    {
        const int attempts = 16;
        var registry = TestRooms.CreateRegistry();
        var created = CreateStartedRoom(registry);
        var player = registry.Join(created.Code, "Ona");

        var succeeded = new ConcurrentBag<PlayerAnswer>();
        var duplicateExceptions = new ConcurrentBag<AlreadyAnsweredException>();
        using var startGate = new Barrier(attempts);

        var tasks = Enumerable.Range(0, attempts).Select(option => Task.Run(() =>
        {
            startGate.SignalAndWait();

            try
            {
                var answer = registry.SubmitAnswer(created.Code, player.Id, option % 4);
                succeeded.Add(answer);
            }
            catch (AlreadyAnsweredException ex)
            {
                duplicateExceptions.Add(ex);
            }
        })).ToArray();

        await Task.WhenAll(tasks);

        var snapshot = registry.GetSnapshot(created.Code);

        Assert.Single(succeeded);
        Assert.Equal(attempts - 1, duplicateExceptions.Count);
        Assert.Single(snapshot.Answers);
        Assert.Equal(player.Id, snapshot.Answers[0].PlayerId);
        Assert.Equal(0, snapshot.Answers[0].QuestionIndex);
    }

    [Fact]
    public async Task SubmitAnswer_ConcurrentSubmissionsAcrossQuestions_TracksPerQuestionAnswers()
    {
        const int playerCount = 12;
        var registry = TestRooms.CreateRegistry();
        var created = CreateStartedRoom(registry, DefaultSettings with { MaxPlayers = playerCount }, questionCount: 2);

        var players = Enumerable.Range(1, playerCount)
            .Select(i => registry.Join(created.Code, $"Player {i}"))
            .ToList();

        await Task.WhenAll(players.Select((p, idx) => Task.Run(() =>
            registry.SubmitAnswer(created.Code, p.Id, idx % 4))));

        registry.Next(created.Code, created.HostToken);
        registry.Next(created.Code, created.HostToken);
        registry.Next(created.Code, created.HostToken);

        using var startGate = new Barrier(playerCount);
        await Task.WhenAll(players.Select((p, idx) => Task.Run(() =>
        {
            startGate.SignalAndWait();
            return registry.SubmitAnswer(created.Code, p.Id, (idx + 1) % 4);
        })));

        var snapshot = registry.GetSnapshot(created.Code);

        Assert.Equal(playerCount * 2, snapshot.Answers.Count);
        Assert.Equal(playerCount, snapshot.Answers.Count(a => a.QuestionIndex == 0));
        Assert.Equal(playerCount, snapshot.Answers.Count(a => a.QuestionIndex == 1));
    }

    private static CreatedRoom CreateStartedRoom(
        RoomRegistry registry,
        RoomSettings? settings = null,
        int questionCount = 3)
    {
        var deck = new Deck("Test Deck");

        for (int n = 1; n <= questionCount; n++)
        {
            deck.AddQuestion(new Question($"Question {n}?", ["A", "B", "C", "D"], correctIndex: 0));
        }

        var created = registry.CreateRoom(deck, settings ?? DefaultSettings);
        registry.Start(created.Code, created.HostToken);
        return created;
    }

    private static readonly DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
}