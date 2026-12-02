using Trackwise.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Trackwise.Infrastructure.Persistence.Configurations.Monday;

internal sealed class MondayStatusChangeConfiguration : IEntityTypeConfiguration<MondayStatusChange>
{
    public void Configure(EntityTypeBuilder<MondayStatusChange> builder)
    {
        builder.ToTable("monday_status_changes");
        builder.HasKey(x => x.Id);

        builder.HasIndex(x => new { x.MondayItemId, x.ChangedAt });
        builder.HasIndex(x => new { x.Kind, x.ChangedAt });

        builder.Property(x => x.FromStatus).HasMaxLength(100);
        builder.Property(x => x.ToStatus).HasMaxLength(100);

        builder.HasOne<MondayItem>()
            .WithMany()
            .HasForeignKey(x => x.MondayItemId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
