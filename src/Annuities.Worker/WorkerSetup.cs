using Annuities.Application.Abstractions;
using Annuities.Application.Payments;
using Annuities.Application.Remuneration;
using Annuities.Infrastructure;
using Annuities.Infrastructure.Messaging;
using Annuities.Infrastructure.Telemetry;
using Annuities.Worker.Messaging;
using Annuities.Worker.Payments;
using RabbitMQ.Client;

namespace Annuities.Worker;

public static class WorkerSetup
{
    public static async Task AddWorkerAsync(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Annuities")
            ?? throw new InvalidOperationException("The Annuities connection string is missing.");
        var rabbitMqUri = configuration.GetConnectionString("RabbitMq")
            ?? throw new InvalidOperationException("The RabbitMq connection string is missing.");

        services.AddInfrastructure(connectionString);
        services.AddTelemetry(configuration, "annuities-worker");
        services.AddSingleton<ICurrentUser, SystemUser>();

        // One connection for the whole Worker; each hosted service opens its own channel on it.
        var connection = await new ConnectionFactory { Uri = new Uri(rabbitMqUri) }.CreateConnectionAsync();
        await RabbitMqTopology.DeclareAsync(connection);
        services.AddSingleton(connection);

        services.AddScoped<RecordRemunerationHandler>();
        services.AddScoped<CreateIncomeScheduleHandler>();
        services.AddScoped<StopPaymentsHandler>();
        services.AddScoped<StartPaymentRunHandler>();
        services.AddScoped<DispatchPaymentHandler>();

        services.AddHostedService<OutboxRelay>();
        services.AddHostedService<RemunerationConsumer>();
        services.AddHostedService<PaymentsConsumer>();
        services.AddHostedService<PaymentDispatchConsumer>();
        services.AddHostedService<PaymentRunScheduler>();
    }
}
