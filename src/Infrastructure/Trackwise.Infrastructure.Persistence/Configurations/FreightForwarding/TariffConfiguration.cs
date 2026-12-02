using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Trackwise.Domain.Entities;

namespace Trackwise.Infrastructure.Persistence.Configurations.FreightForwarding;

internal sealed class TariffConfiguration : IEntityTypeConfiguration<Tariff>
{
    public void Configure(EntityTypeBuilder<Tariff> builder)
    {
        builder.ToTable("tariffs");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.Direction)
            .IsRequired();

        builder.Property(x => x.Currency)
            .HasMaxLength(3)
            .IsRequired(); // ISO 4217

        builder.Property(x => x.ServiceLevel)
            .IsRequired();

        builder.Property(x => x.ContractRef)
            .HasMaxLength(100);

        builder.Property(x => x.OriginLane)
            .HasMaxLength(50);

        builder.Property(x => x.DestinationLane)
            .HasMaxLength(50);

        builder.Property(x => x.EffectiveFrom)
            .IsRequired();

        builder.Property(x => x.EffectiveTo)
            .IsRequired(false);

        builder.Property(x => x.Version)
            .IsRequired();

        builder.Property(x => x.SupersedesTariffId)
            .IsRequired(false);

        builder.Property(x => x.IsActive)
            .IsRequired();

        builder.Property(x => x.AutoSyncWithSource)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        // Relationships
        builder.HasOne(x => x.Carrier)
            .WithMany(c => c.Tariffs)
            .HasForeignKey(x => x.CarrierId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Customer)
            .WithMany()
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ContainerType)
            .WithMany()
            .HasForeignKey(x => x.ContainerTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        // Backing field access for encapsulated collections
        builder.Navigation(x => x.Rates)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Navigation(x => x.History)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        // Indexes
        builder.HasIndex(x => x.ContainerTypeId);
        builder.HasIndex(x => x.CarrierId);
    }
}
