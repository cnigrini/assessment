using Annuities.Api.Auth;
using Annuities.Application.Applications;
using Annuities.Domain.Applications;
using Annuities.Domain.Common;

namespace Annuities.Api.Applications;

public sealed record CaptureApplicationRequest(Guid QuoteId, string OwnerIdNumber, List<Person> Lives);

public sealed record FundsClearedRequest(DateOnly ClearedOn);

public sealed record TaxNumberRequest(string TaxNumber);

public static class ApplicationEndpoints
{
    public static void MapApplicationEndpoints(this WebApplication app)
    {
        var applications = app.MapGroup("/applications");

        applications.MapPost("/", Capture).RequireAuthorization(Policies.Adviser);
        applications.MapGet("/", ListInProgress).RequireAuthorization(Policies.Reader);
        applications.MapGet("/{applicationId:guid}", Get).RequireAuthorization(Policies.Reader);
        applications.MapPost("/{applicationId:guid}/requirements/{requirementId:guid}/complete", CompleteRequirement)
            .RequireAuthorization(Policies.Administrator);
        applications.MapPost("/{applicationId:guid}/tax-number", RecordTaxNumber).RequireAuthorization(Policies.Administrator);
        applications.MapPost("/{applicationId:guid}/funds-cleared", RecordFundsCleared).RequireAuthorization(Policies.Administrator);
        applications.MapPost("/{applicationId:guid}/accept-new-quote", AcceptNewQuote).RequireAuthorization(Policies.Adviser);
    }

    private static async Task<IResult> Capture(CaptureApplicationRequest request, CaptureApplicationHandler handler)
    {
        var application = await handler.HandleAsync(new CaptureApplicationCommand(request.QuoteId, request.OwnerIdNumber, request.Lives));

        return application is null
            ? Results.NotFound()
            : Results.Created($"/applications/{application.Id}", ApplicationResponse.From(application));
    }

    private static async Task<IResult> ListInProgress(ListApplicationsInProgressHandler handler)
    {
        var applications = await handler.HandleAsync();

        return Results.Ok(applications.Select(ApplicationResponse.From).ToList());
    }

    private static async Task<IResult> Get(Guid applicationId, GetApplicationHandler handler)
    {
        return ToResult(await handler.HandleAsync(applicationId));
    }

    private static async Task<IResult> CompleteRequirement(Guid applicationId, Guid requirementId, CompleteRequirementHandler handler)
    {
        return ToResult(await handler.HandleAsync(applicationId, requirementId));
    }

    private static async Task<IResult> RecordTaxNumber(Guid applicationId, TaxNumberRequest request, RecordTaxNumberHandler handler)
    {
        var application = await handler.HandleAsync(applicationId, request.TaxNumber);

        return application is null ? Results.NotFound() : Results.Ok(ApplicationResponse.From(application));
    }

    private static async Task<IResult> RecordFundsCleared(Guid applicationId, FundsClearedRequest request, RecordFundsClearedHandler handler)
    {
        return ToResult(await handler.HandleAsync(applicationId, request.ClearedOn));
    }

    private static async Task<IResult> AcceptNewQuote(Guid applicationId, AcceptNewQuoteHandler handler)
    {
        return ToResult(await handler.HandleAsync(applicationId));
    }

    private static IResult ToResult(AnnuityApplication? application)
    {
        return application is null ? Results.NotFound() : Results.Ok(ApplicationResponse.From(application));
    }
}
