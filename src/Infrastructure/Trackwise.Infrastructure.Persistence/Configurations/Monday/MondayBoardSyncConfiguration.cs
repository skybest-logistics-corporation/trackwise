using Trackwise.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Trackwise.Infrastructure.Persistence.Configurations.Monday;

internal sealed class MondayBoardSyncConfiguration : IEntityTypeConfiguration<MondayBoardSync>
{
    public void Configure(EntityTypeBuilder<MondayBoardSync> builder)
    {
        builder.ToTable("monday_board_syncs");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.BoardId).IsUnique();
        builder.Property(x => x.LastError).HasMaxLength(1000);
    }
}
