using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Trackwise.Domain.Entities;

namespace Trackwise.Infrastructure.Persistence.Configurations.FreightForwarding;

internal sealed class TariffRateConfiguration : IEntityTypeConfiguration<TariffRate>
{
    public void Configure(EntityTypeBuilder<TariffRate> builder)
    {
        builder.ToTable("tariff_rates");

        builder.HasKey(x => x.Id);

        // Computed properties (not mapped to columns)
        builder.Ignore(x => x.IsPureSellingCharge);
        builder.Ignore(x => x.SourceCurrency);

        builder.Property(x => x.PricingModel)
            .IsRequired();

        builder.Property(x => x.Unit)
            .HasMaxLength(20)
            .IsRequired();

        // Unit rates use 4 decimal places (e.g., $0.1250/kg); totals/caps use 2 decimal places
        builder.Property(x => x.BaseAmount)
            .HasPrecision(18, 4)
            .IsRequired();

        builder.Property(x => x.EstimatedBuyingAmount)
            .HasPrecision(18, 4)
            .IsRequired(false);

        builder.Property(x => x.Minimum)
            .HasPrecision(18, 2);

        builder.Property(x => x.Maximum)
            .HasPrecision(18, 2);

        builder.Property(x => x.FreeDays)
            .IsRequired(false);

        builder.Property(x => x.RateAfterFreeDays)
            .HasPrecision(18, 4);

        builder.Property(x => x.BuyingRateAfterFreeDays)
            .HasPrecision(18, 4);

        builder.Property(x => x.Percentage)
            .HasPrecision(18, 4);

        builder.Property(x => x.PercentageBase)
            .HasMaxLength(20);

        builder.Property(x => x.BreakpointJson)
            .HasColumnType("text");

        builder.Property(x => x.BreakpointMode)
            .IsRequired();

        // Carrier Origin & Auto-Sync fields
        builder.Property(x => x.SourceTariffRateId)
            .IsRequired(false);

        builder.Property(x => x.AutoSyncWithSource)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(x => x.LastSyncedAt)
            .IsRequired(false);

        builder.Property(x => x.MarkupType)
            .IsRequired();

        builder.Property(x => x.MarkupValue)
            .HasPrecision(18, 4)
            .IsRequired(false);

        // Relationships
        builder.HasOne(x => x.Tariff)
            .WithMany(t => t.Rates)
            .HasForeignKey(x => x.TariffId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.ChargeCode)
            .WithMany(x => x.Rates)
            .HasForeignKey(x => x.ChargeCodeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.SourceTariffRate)
            .WithMany()
            .HasForeignKey(x => x.SourceTariffRateId)
            .OnDelete(DeleteBehavior.SetNull);

        // Indexes
        builder.HasIndex(x => new { x.TariffId, x.ChargeCodeId });

        // Fast lookup when a Carrier Buying Tariff is updated/superseded and triggers Auto-Sync
        builder.HasIndex(x => x.SourceTariffRateId)
            .HasFilter("source_tariff_rate_id IS NOT NULL");
    }
}
