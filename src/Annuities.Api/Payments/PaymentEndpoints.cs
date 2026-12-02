using Annuities.Api.Auth;
using Annuities.Application.Payments;
using Annuities.Domain.Payments;

namespace Annuities.Api.Payments;

public sealed record BankAccountRequest(string AccountHolder, string AccountNumber, string BranchCode);

public sealed record StartPaymentRunRequest(int Year, int Month);

public sealed record BankOutcomeRequest(bool Paid, string? Reason);

public static class PaymentEndpoints
{
    public static void MapPaymentEndpoints(this WebApplication app)
    {
        app.MapPost("/plans/{planId:guid}/bank-account", RecordBankAccount).RequireAuthorization(Policies.Administrator);
        app.MapGet("/plans/{planId:guid}/payments", GetPlanPayments).RequireAuthorization(Policies.Reader);

        // The Worker starts each month's run on its instruction date. An administrator can also start one here.
        app.MapPost("/payment-runs", StartPaymentRun).RequireAuthorization(Policies.Administrator);
        app.MapGet("/payment-runs/{year:int}/{month:int}", GetPaymentRun).RequireAuthorization(Policies.Administrator);

        // Stands in for the bank's later answer on a payment it accepted.
        app.MapPost("/payments/{paymentReference}/bank-outcome", RecordBankOutcome).RequireAuthorization(Policies.Administrator);
    }

    private static async Task<IResult> RecordBankAccount(Guid planId, BankAccountRequest request, RecordBankAccountHandler handler)
    {
        var schedule = await handler.HandleAsync(planId, new BankAccount(request.AccountHolder, request.AccountNumber, request.BranchCode));

        return schedule is null ? Results.NotFound() : Results.Ok(IncomeScheduleResponse.From(schedule));
    }

    private static async Task<IResult> GetPlanPayments(Guid planId, GetPlanPaymentsHandler handler)
    {
        var payments = await handler.HandleAsync(planId);

        return payments is null ? Results.NotFound() : Results.Ok(PlanPaymentsResponse.From(payments));
    }

    // A month is only ever run once. Starting a month that was already run returns that run unchanged,
    // and the response says so, because plans added since then are not paid for that month.
    private static async Task<IResult> StartPaymentRun(StartPaymentRunRequest request, StartPaymentRunHandler startRun, GetPaymentRunHandler getRun)
    {
        var alreadyRun = await getRun.HandleAsync(request.Year, request.Month) is not null;
        var run = await startRun.HandleAsync(request.Year, request.Month);

        return Results.Ok(PaymentRunResponse.From(run, startedNow: !alreadyRun));
    }

    private static async Task<IResult> GetPaymentRun(int year, int month, GetPaymentRunHandler handler)
    {
        var run = await handler.HandleAsync(year, month);

        return run is null ? Results.NotFound() : Results.Ok(PaymentRunResponse.From(run, startedNow: false));
    }

    private static async Task<IResult> RecordBankOutcome(string paymentReference, BankOutcomeRequest request, RecordBankOutcomeHandler handler)
    {
        var instruction = await handler.HandleAsync(new RecordBankOutcomeCommand(paymentReference, request.Paid, request.Reason));

        return instruction is null ? Results.NotFound() : Results.Ok(PaymentResponse.From(instruction));
    }
}
