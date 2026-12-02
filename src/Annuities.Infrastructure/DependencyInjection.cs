using Annuities.Application.Abstractions;
using Annuities.Application.AnnuityAdministration;
using Annuities.Application.Applications;
using Annuities.Application.Payments;
using Annuities.Application.Quotation;
using Annuities.Application.Remuneration;
using Annuities.Application.Servicing;
using Annuities.Domain.Common;
using Annuities.Infrastructure.External;
using Annuities.Infrastructure.Persistence;
using Annuities.Infrastructure.Products;
using Annuities.Infrastructure.ReferenceData;
using Annuities.Infrastructure.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Annuities.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        // The products and reference-data folders are copied next to the binaries.
        var productsFolder = Path.Combine(AppContext.BaseDirectory, "products");
        var holidaysFile = Path.Combine(AppContext.BaseDirectory, "reference-data", "public-holidays.json");
        var taxTableFile = Path.Combine(AppContext.BaseDirectory, "reference-data", "tax-table.json");

        // Kerberos (GSS) encryption is not used. Without this, Npgsql looks for the Kerberos library on its
        // first connection, and the slim .NET Docker images print "libgssapi_krb5.so.2: cannot open shared object file".
        var database = new NpgsqlConnectionStringBuilder(connectionString) { GssEncryptionMode = GssEncryptionMode.Disable };

        // Plans and applications each have two collections (lives and covers, lives and requirements).
        // Loading each collection with its own query stops the rows multiplying in one big join.
        services.AddDbContext<AnnuitiesDbContext>(options =>
            options.UseNpgsql(database.ConnectionString, npgsql => npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)));
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<AnnuitiesDbContext>());
        services.AddScoped<IAuditLog, AuditLog>();
        services.AddScoped<IOutbox, Outbox>();
        services.AddScoped<IInbox, Inbox>();
        services.AddScoped<IQuoteRepository, QuoteRepository>();
        services.AddScoped<IApplicationRepository, ApplicationRepository>();
        services.AddScoped<IPlanRepository, PlanRepository>();
        services.AddScoped<IRemunerationRepository, RemunerationRepository>();
        services.AddScoped<IIncomeScheduleRepository, IncomeScheduleRepository>();
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<IDeathNotificationRepository, DeathNotificationRepository>();

        services.AddSingleton<IProductCatalogue>(new ProductCatalogue(productsFolder));
        services.AddSingleton<IEligibilityEvaluator>(new RulesEngineEligibilityEvaluator(productsFolder));
        services.AddSingleton(new BusinessCalendar(PublicHolidays.Load(holidaysFile)));
        services.AddSingleton(TaxTableFile.Load(taxTableFile));
        services.AddSingleton<SimulatedBank>();
        services.AddSingleton<IPaymentGateway>(provider => provider.GetRequiredService<SimulatedBank>());
        services.AddSingleton(TimeProvider.System);

        return services;
    }
}
