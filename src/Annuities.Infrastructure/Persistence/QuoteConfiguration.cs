using Annuities.Domain.Quotation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Annuities.Infrastructure.Persistence;

public sealed class QuoteConfiguration : IEntityTypeConfiguration<Quote>
{
    public void Configure(EntityTypeBuilder<Quote> builder)
    {
        builder.ToTable("Quotes");
        builder.HasKey(quote => quote.Id);

        builder.Property(quote => quote.ProductCode).HasMaxLength(20);
        builder.Property(quote => quote.AdviserId).HasMaxLength(100);
        builder.Property(quote => quote.AdviserFeeRate).HasPrecision(9, 6);
        builder.Property(quote => quote.Status).HasConversion<string>().HasMaxLength(30);

        // The pricing breakdown is stored in the same row as the quote.
        builder.OwnsOne(quote => quote.Pricing);
    }
}
