namespace FinalsWeek.Application;

using System.Diagnostics.Metrics;

public sealed class FinalsWeekMetrics
{
    public const string MeterName = "FinalsWeek";
    public const string PlayersJoinedName = "finalsweek.players.joined";
    public const string QuestionsImportedName = "finalsweek.questions.imported";
    public const string ActiveRoomsName = "finalsweek.rooms.active";
    private readonly Meter meter;
    private readonly Counter<long> playersJoined;
    private readonly Counter<long> questionsImported;

    public FinalsWeekMetrics(IMeterFactory meterFactory)
    {
        ArgumentNullException.ThrowIfNull(meterFactory);

        meter = meterFactory.Create(MeterName);
        playersJoined = meter.CreateCounter<long>(PlayersJoinedName, unit: "{player}", description: "How many players have successfuly joined");
        questionsImported = meter.CreateCounter<long>(QuestionsImportedName, unit: "{question}", description: "How many questions are saved by importing");
    }

    public void PlayerJoined() => playersJoined.Add(1);

    public void QuestionsImported(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        questionsImported.Add(count);
    }

    public void ObserveActiveRooms(Func<int> countActiveRooms)
    {
        ArgumentNullException.ThrowIfNull(countActiveRooms);
        meter.CreateObservableGauge(ActiveRoomsName, countActiveRooms, unit: "{room}", description: "Number of rooms that haven't finished");
    }
}