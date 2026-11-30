using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Throughline.Modules.MasterData.Infrastructure.Db.Models;

namespace Throughline.Modules.MasterData.Infrastructure.Db.Configurations;

internal sealed class OwnerRecordConfiguration : IEntityTypeConfiguration<OwnerRecord>
{
    public void Configure(EntityTypeBuilder<OwnerRecord> builder)
    {
        builder.ToTable("owners");

        builder.HasKey(o => o.Id).HasName("pk_owners");
        builder.Property(o => o.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(o => o.Name).HasColumnName("name").HasMaxLength(100);
    }
}
