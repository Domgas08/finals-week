namespace FinalsWeek.Core.Tests;

using System.Diagnostics.Metrics;
using FinalsWeek.Application;
using Microsoft.Extensions.DependencyInjection;

internal static class TestRooms
{
    public static IMeterFactory CreateMeterFactory() =>
        new ServiceCollection()
            .AddMetrics()
            .BuildServiceProvider()
            .GetRequiredService<IMeterFactory>();

    public static RoomRegistry CreateRegistry(IMeterFactory? meterFactory = null) =>
        new(new FinalsWeekMetrics(meterFactory ?? CreateMeterFactory()), TimeProvider.System);
}