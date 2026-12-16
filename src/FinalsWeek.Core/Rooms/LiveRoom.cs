namespace FinalsWeek.Core;

using System.Reflection.Metadata;
using FinalsWeek.Core.Exceptions;

public class LiveRoom
{
    private readonly string hostToken;
    private readonly List<Question> questions;
    private readonly List<RoomPlayer> players = [];
    private readonly List<PlayerAnswer> answers = [];

    public DateTimeOffset? QuestionStartedAt { get; private set; }

    public DateTimeOffset? CurrentDeadline =>
        CurrentQuestion is not null && QuestionStartedAt is { } started
            ? started.AddSeconds(Settings.TimeLimitSeconds)
            : null;

    public LiveRoom(
        string code,
        Guid deckId,
        string hostToken,
        RoomSettings settings,
        List<Question> questionList)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(hostToken);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(questionList);

        ValidateLiveRoom(deckId, settings, questionList);

        Code = code;
        DeckId = deckId;
        this.hostToken = hostToken;
        Settings = settings;
        questions = questionList.ToList();

        Scoreboard = new Scoreboard(this);
        State = RoomState.Lobby;
        CurrentQuestionIndex = -1;
    }

    public string Code { get; }

    public Guid DeckId { get; }

    public RoomSettings Settings { get; }

    public Scoreboard Scoreboard { get; }

    public RoomState State { get; private set; }

    public QuestionPhase Phase { get; private set; }

    public int CurrentQuestionIndex { get; private set; }

    public IReadOnlyList<Question> Questions => questions.AsReadOnly();

    public IReadOnlyList<RoomPlayer> Players => players.AsReadOnly();

    public IReadOnlyList<PlayerAnswer> Answers => answers.AsReadOnly();

    public Question? CurrentQuestion =>
        State == RoomState.InProgress && CurrentQuestionIndex >= 0 && CurrentQuestionIndex < questions.Count
            ? questions[CurrentQuestionIndex]
            : null;

    public RoomPlayer Join(string displayName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);

        ValidateJoinConditions();

        string uniqueName = MakeDisplayNameUnique(displayName.Trim());
        var player = new RoomPlayer(Guid.NewGuid(), uniqueName);
        players.Add(player);

        return player;
    }

    public void Start(string requestedHostToken, DateTimeOffset now)
    {
        ValidateHostToken(requestedHostToken);

        if (State != RoomState.Lobby)
        {
            throw new InvalidRoomStateException(Code, State, "Start()");
        }

        QuestionStartedAt = now;
        State = RoomState.InProgress;
        CurrentQuestionIndex = 0;
        Phase = QuestionPhase.Answering;
    }

    public void Next(string requestedHostToken, DateTimeOffset now)
    {
        ValidateHostToken(requestedHostToken);

        if (State != RoomState.InProgress)
        {
            throw new InvalidRoomStateException(Code, State, "Next()");
        }

        if (Phase == QuestionPhase.Answering)
        {
            Phase = QuestionPhase.Reveal;
            return;
        }

        if (Phase == QuestionPhase.Reveal)
        {
            Phase = QuestionPhase.Scoreboard;
            return;
        }

        if (CurrentQuestionIndex + 1 >= questions.Count)
        {
            State = RoomState.Finished;
            return;
        }

        QuestionStartedAt = now;
        CurrentQuestionIndex++;
        Phase = QuestionPhase.Answering;
    }

    public void End(string requestedHostToken)
    {
        ValidateHostToken(requestedHostToken);

        if (State == RoomState.Finished)
        {
            throw new InvalidRoomStateException(Code, State, "End()");
        }

        QuestionStartedAt = null;
        State = RoomState.Finished;
    }

    public bool RevealIfTimeUp(DateTimeOffset now)
    {
        if (State == RoomState.InProgress && Phase == QuestionPhase.Answering && CurrentDeadline is { } deadline && now >= deadline)
        {
            Phase = QuestionPhase.Reveal;
            return true;
        }

        return false;
    }

    public IReadOnlyList<PlayerScore> GetScoreboard()
    {
        return players
            .Select(p => new PlayerScore(p.Id, p.DisplayName, answers
                .Where(a => a.PlayerId == p.Id)
                .Sum(a => AnswerGrader.Grade(questions[a.QuestionIndex], a.OptionIndex).PointsAwarded)))
            .OrderByDescending(s => s.Points)
            .ThenBy(s => s.DisplayName)
            .ToList();
    }

    public PlayerAnswer SubmitAnswer(Guid playerId, int optionIndex, DateTimeOffset now)
    {
        ValidateSubmitAnswer(playerId, optionIndex, now);

        var answer = new PlayerAnswer(playerId, CurrentQuestionIndex, optionIndex, now);
        answers.Add(answer);
        Scoreboard.RecordAnswer(answer);
        return answer;
    }

    private void ValidateSubmitAnswer(Guid playerId, int optionIndex, DateTimeOffset now)
    {
        if (CurrentDeadline is { } deadline && now > deadline)
        {
            throw new AnswerTooLateException(Code);
        }

        if (State != RoomState.InProgress || CurrentQuestion is null)
        {
            throw new InvalidRoomStateException(Code, State, "SubmitAnswer()");
        }

        if (Phase != QuestionPhase.Answering)
        {
            throw new InvalidRoomStateException(Code, State, "SubmitAnswer()");
        }

        if (playerId == Guid.Empty || !players.Any(p => p.Id == playerId))
        {
            throw new PlayerNotInRoomException(Code);
        }

        if (optionIndex < 0 || optionIndex >= CurrentQuestion.Options.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(optionIndex),
                $"Option index must be between 0 and {CurrentQuestion.Options.Count - 1}.");
        }

        if (answers.Any(a => a.QuestionIndex == CurrentQuestionIndex && a.PlayerId == playerId))
        {
            throw new AlreadyAnsweredException(Code);
        }
    }

    private void ValidateLiveRoom(Guid deckId, RoomSettings settings, List<Question> questionList)
    {
        if (deckId == Guid.Empty)
        {
            throw new ArgumentException("Deck ID cannot be empty.", nameof(deckId));
        }

        if (settings.TimeLimitSeconds < 5)
        {
            throw new ArgumentOutOfRangeException(nameof(settings), "Time limit per question must be at least 5 seconds.");
        }

        if (settings.MaxPlayers < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(settings), "Maximum number of players must be at least 1.");
        }

        if (questionList.Count == 0)
        {
            throw new ArgumentException("A live room must have at least one question.", nameof(questionList));
        }
    }

    private void ValidateJoinConditions()
    {
        if (State == RoomState.Finished)
        {
            throw new RoomAlreadyFinishedException(Code);
        }

        if (State == RoomState.InProgress && !Settings.AllowLateJoin)
        {
            throw new RoomAlreadyStartedException(Code);
        }

        if (players.Count >= Settings.MaxPlayers)
        {
            throw new RoomFullException(Code, Settings.MaxPlayers);
        }
    }

    private void ValidateHostToken(string requestedHostToken)
    {
        if (string.IsNullOrWhiteSpace(requestedHostToken) ||
            !string.Equals(hostToken, requestedHostToken, StringComparison.Ordinal))
        {
            throw new InvalidHostTokenException(Code);
        }
    }

    private string MakeDisplayNameUnique(string baseName)
    {
        if (!players.Any(p => string.Equals(p.DisplayName, baseName, StringComparison.OrdinalIgnoreCase)))
        {
            return baseName;
        }

        int i = 2;
        while (true)
        {
            string numerized = $"{baseName} ({i})";
            if (!players.Any(p => string.Equals(p.DisplayName, numerized, StringComparison.OrdinalIgnoreCase)))
            {
                return numerized;
            }

            i++;
        }
    }
}