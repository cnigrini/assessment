using System.Net.Http.Headers;
using System.Net.Http.Json;
using Annuities.Api.Auth;
using Annuities.Worker;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace Annuities.IntegrationTests;

// Runs the real API in memory and the real Worker alongside it,
// against PostgreSQL and RabbitMQ in containers.
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17").Build();
    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder("rabbitmq:4.1-management").Build();
    private IHost? _worker;

    public IServiceProvider WorkerServices => _worker!.Services;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbitMq.StartAsync());

        // Read by the API's configuration when it starts.
        Environment.SetEnvironmentVariable("ConnectionStrings__Annuities", _postgres.GetConnectionString());

        // Starting the API applies the database migrations, which the Worker needs.
        _ = Services;

        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Annuities"] = _postgres.GetConnectionString(),
            ["ConnectionStrings:RabbitMq"] = _rabbitMq.GetConnectionString(),
        });
        await builder.Services.AddWorkerAsync(builder.Configuration);

        _worker = builder.Build();
        await _worker.StartAsync();
    }

    public new async Task DisposeAsync()
    {
        if (_worker is not null)
        {
            await _worker.StopAsync();
            _worker.Dispose();
        }

        await base.DisposeAsync();
        await _rabbitMq.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    // A client signed in as one of the demo users (the password matches the user name).
    public async Task<HttpClient> ClientFor(string userName)
    {
        var client = CreateClient();

        var response = await client.PostAsJsonAsync("/auth/token", new TokenRequest(userName, userName));
        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<TokenResponse>();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.AccessToken);
        return client;
    }
}
