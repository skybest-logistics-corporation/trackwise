using Trackwise.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Trackwise.Infrastructure.Persistence.Configurations.Monday;

internal sealed class MondayItemConfiguration : IEntityTypeConfiguration<MondayItem>
{
    public void Configure(EntityTypeBuilder<MondayItem> builder)
    {
        builder.ToTable("monday_items");
        builder.HasKey(x => x.Id);

        builder.HasIndex(x => x.ItemId).IsUnique();
        builder.HasIndex(x => new { x.Kind, x.Date });

        builder.Property(x => x.Name).HasMaxLength(300).IsRequired();
        builder.Property(x => x.GroupTitle).HasMaxLength(200);
        builder.Property(x => x.Status).HasMaxLength(100);
        builder.Property(x => x.Service).HasMaxLength(100);
        builder.Property(x => x.Reason).HasMaxLength(200);
        builder.Property(x => x.ReferenceNumber).HasMaxLength(40);
        builder.Property(x => x.SyncProblem).HasMaxLength(500);
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.Cost).HasPrecision(18, 2);
        builder.Property(x => x.ValuesJson).HasColumnType("jsonb").IsRequired();
    }
}
