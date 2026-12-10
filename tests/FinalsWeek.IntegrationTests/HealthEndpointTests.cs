namespace FinalsWeek.IntegrationTests;

using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

public class HealthEndpointTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    [Theory]
    [InlineData("/health")]
    [InlineData("/health/live")]
    public async Task HealthEndpoint_DatabaseRunning_ReturnsHealthy(string path)
    {
        await using var app = new WebApplicationFactory<Program>();
        await using var factory = app.WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:DefaultConnection", fixture.ConnectionString));
        using var client = factory.CreateClient();

        var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }
}