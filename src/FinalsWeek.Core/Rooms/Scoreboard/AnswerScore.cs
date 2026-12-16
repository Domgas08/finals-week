namespace FinalsWeek.Core;

public sealed record AnswerScore(
    Guid PlayerId,
    int QuestionIndex,
    int Points,
    bool IsCorrect);