namespace FinalsWeek.Application;

using System.Diagnostics.Metrics;

public sealed class FinalsWeekMetrics
{
    public const string MeterName = "FinalsWeek";
    public const string PlayersJoinedName = "finalsweek.players.joined";
    public const string ActiveRoomsName = "finalsweek.rooms.active";
    private readonly Meter meter;
    private readonly Counter<long> playersJoined;

    public FinalsWeekMetrics(IMeterFactory meterFactory)
    {
        ArgumentNullException.ThrowIfNull(meterFactory);

        meter = meterFactory.Create(MeterName);
        playersJoined = meter.CreateCounter<long>(PlayersJoinedName, unit: "{player}", description: "How many players have successfully joined");
    }

    public void PlayerJoined() => playersJoined.Add(1);

    public void ObserveActiveRooms(Func<int> countActiveRooms)
    {
        ArgumentNullException.ThrowIfNull(countActiveRooms);
        meter.CreateObservableGauge(ActiveRoomsName, countActiveRooms, unit: "{room}", description: "Number of rooms that haven't finished");
    }
}