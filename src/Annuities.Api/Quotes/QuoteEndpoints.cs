using Annuities.Api.Auth;
using Annuities.Application.Quotation;

namespace Annuities.Api.Quotes;

public sealed record CreateQuoteRequest(
    string ProductCode,
    decimal PurchaseAmount,
    decimal AdviserFeeRate,
    List<DateOnly> LivesDatesOfBirth);

public static class QuoteEndpoints
{
    public static void MapQuoteEndpoints(this WebApplication app)
    {
        var quotes = app.MapGroup("/quotes");

        quotes.MapPost("/", CreateQuote).RequireAuthorization(Policies.Adviser);
        quotes.MapGet("/{quoteId:guid}", GetQuote).RequireAuthorization(Policies.Reader);
    }

    private static async Task<IResult> CreateQuote(CreateQuoteRequest request, CreateQuoteHandler handler)
    {
        if (request.LivesDatesOfBirth is null || request.LivesDatesOfBirth.Count is < 1 or > 2)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["livesDatesOfBirth"] = ["Give the date of birth of one life, or two joint lives."],
            });
        }

        var quote = await handler.HandleAsync(new CreateQuoteCommand(
            request.ProductCode, request.PurchaseAmount, request.AdviserFeeRate, request.LivesDatesOfBirth));

        return Results.Created($"/quotes/{quote.Id}", QuoteResponse.From(quote));
    }

    private static async Task<IResult> GetQuote(Guid quoteId, GetQuoteHandler handler)
    {
        var quote = await handler.HandleAsync(quoteId);

        return quote is null ? Results.NotFound() : Results.Ok(QuoteResponse.From(quote));
    }
}
