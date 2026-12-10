namespace FinalsWeek.Core;

public sealed record PlayerAnswer(
    Guid PlayerId,
    int QuestionIndex,
    int OptionIndex,
    DateTimeOffset AnsweredAtUtc);