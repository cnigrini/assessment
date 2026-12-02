using Annuities.Application.Abstractions;
using Annuities.Application.Payments;
using Annuities.Domain.Common;
using Annuities.Domain.Payments;
using Annuities.Infrastructure.Telemetry;

namespace Annuities.Worker.Payments;

// Starts this month's payment run on its instruction date: two business days before the payment date (appendix A3).
// It checks every hour. Starting a month that has already run does nothing, so checking often is safe.
public sealed class PaymentRunScheduler(
    IServiceScopeFactory scopes,
    BusinessCalendar calendar,
    TimeProvider time,
    ILogger<PaymentRunScheduler> logger) : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunIfDueAsync();
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "The payment run check failed");
            }

            await Task.Delay(CheckInterval, stoppingToken);
        }
    }

    private async Task RunIfDueAsync()
    {
        var today = time.Today();
        var dates = new PaymentDateRule(calendar).For(today.Year, today.Month);

        if (today < dates.InstructionDate)
        {
            return;
        }

        using var activity = Tracing.Source.StartActivity("payment run");
        await using var scope = scopes.CreateAsyncScope();
        var run = await scope.ServiceProvider.GetRequiredService<StartPaymentRunHandler>().HandleAsync(today.Year, today.Month);

        logger.LogInformation("Payment run for {DueMonth}: {InstructionCount} instructions", run.DueMonth, run.InstructionCount);
    }
}
