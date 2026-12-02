using Annuities.Api.Applications;
using Annuities.Api.Auth;
using Annuities.Api.Errors;
using Annuities.Api.Payments;
using Annuities.Api.Plans;
using Annuities.Api.Quotes;
using Annuities.Api.Remuneration;
using Annuities.Api.Servicing;
using Annuities.Application.Abstractions;
using Annuities.Application.AnnuityAdministration;
using Annuities.Application.Applications;
using Annuities.Application.Payments;
using Annuities.Application.Quotation;
using Annuities.Application.Remuneration;
using Annuities.Application.Servicing;
using Annuities.Infrastructure;
using Annuities.Infrastructure.Persistence;
using Annuities.Infrastructure.Telemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Annuities")
    ?? throw new InvalidOperationException("The Annuities connection string is missing.");
var jwt = builder.Configuration.GetSection("Jwt").Get<JwtSettings>()
    ?? throw new InvalidOperationException("The Jwt settings are missing.");

builder.Services.AddInfrastructure(connectionString);
builder.Services.AddTelemetry(builder.Configuration, "annuities-api")
    .WithTracing(tracing => tracing.AddAspNetCoreInstrumentation())
    .WithMetrics(metrics => metrics.AddAspNetCoreInstrumentation());
builder.Services.AddJwtAuthentication(jwt);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<BusinessRuleExceptionHandler>();

builder.Services.AddScoped<QuotePricer>();
builder.Services.AddScoped<CreateQuoteHandler>();
builder.Services.AddScoped<GetQuoteHandler>();

builder.Services.AddScoped<PlanActivation>();
builder.Services.AddScoped<CaptureApplicationHandler>();
builder.Services.AddScoped<GetApplicationHandler>();
builder.Services.AddScoped<ListApplicationsInProgressHandler>();
builder.Services.AddScoped<CompleteRequirementHandler>();
builder.Services.AddScoped<RecordTaxNumberHandler>();
builder.Services.AddScoped<RecordFundsClearedHandler>();
builder.Services.AddScoped<AcceptNewQuoteHandler>();

builder.Services.AddScoped<GetPlanHandler>();
builder.Services.AddScoped<ListPlansHandler>();
builder.Services.AddScoped<GetRemunerationHandler>();

builder.Services.AddScoped<RecordBankAccountHandler>();
builder.Services.AddScoped<GetPlanPaymentsHandler>();
builder.Services.AddScoped<StartPaymentRunHandler>();
builder.Services.AddScoped<GetPaymentRunHandler>();
builder.Services.AddScoped<RecordBankOutcomeHandler>();

builder.Services.AddScoped<NotifyDeathHandler>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "Healthy" }));
app.MapAuthEndpoints();
app.MapQuoteEndpoints();
app.MapApplicationEndpoints();
app.MapPlanEndpoints();
app.MapRemunerationEndpoints();
app.MapPaymentEndpoints();
app.MapServicingEndpoints();

// Apply database migrations on startup, so `docker compose up` gives a working system.
using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<AnnuitiesDbContext>().Database.MigrateAsync();
}

app.Run();

public partial class Program;
