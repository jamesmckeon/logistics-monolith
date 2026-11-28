using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Throughline.Modules.MasterData.Infrastructure.Db.Models;

namespace Throughline.Modules.MasterData.Infrastructure.Db.Configurations;

internal sealed class ProductLineRecordConfiguration : IEntityTypeConfiguration<ProductLineRecord>
{
    public void Configure(EntityTypeBuilder<ProductLineRecord> builder)
    {
        builder.ToTable("product_lines");

        // A product line belongs to its owner, so two owners can use the same code
        builder.HasKey(p => new { p.OwnerId, p.Code }).HasName("pk_product_lines");
        builder.Property(p => p.OwnerId).HasColumnName("owner_id");
        builder.Property(p => p.Code).HasColumnName("code").HasMaxLength(20);
        builder.Property(p => p.Name).HasColumnName("name").HasMaxLength(100);
    }
}
