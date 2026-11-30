using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Throughline.Modules.MasterData.Domain.Skus;
using Throughline.Modules.MasterData.Infrastructure.Db.Models;

namespace Throughline.Modules.MasterData.Infrastructure.Db.Configurations;

internal sealed class SkuRecordConfiguration : IEntityTypeConfiguration<SkuRecord>
{
    /// <summary>
    ///     The unique constraint on owner and code, matched when an add finds the owner already has the code
    /// </summary>
    public const string OwnerCodeConstraintName = "uq_skus_owner_id_code";

    public void Configure(EntityTypeBuilder<SkuRecord> builder)
    {
        builder.ToTable("skus");

        builder.HasKey(s => s.SkuId).HasName("pk_skus");
        builder.Property(s => s.SkuId).HasColumnName("sku_id").HasColumnType("uuid").ValueGeneratedNever();

        builder.Property(s => s.OwnerId).HasColumnName("owner_id");
        builder.Property(s => s.Code).HasColumnName("code").HasMaxLength(SkuCode.MaxLength);
        builder.Property(s => s.ProductLine).HasColumnName("product_line").HasMaxLength(20);
        builder.Property(s => s.IsLotTracked).HasColumnName("is_lot_tracked");
        builder.Property(s => s.IsExpirationTracked).HasColumnName("is_expiration_tracked");
        builder.Property(s => s.CartonQuantity).HasColumnName("carton_quantity");
        builder.Property(s => s.PalletQuantity).HasColumnName("pallet_quantity");
        builder.Property(s => s.CreatedOn).HasColumnName("created_on");
        builder.Property(s => s.CreatedBy).HasColumnName("created_by").HasColumnType("uuid");

        // A SKU code is unique within an owner, not globally
        builder.HasIndex(s => new { s.OwnerId, s.Code })
            .IsUnique()
            .HasDatabaseName(OwnerCodeConstraintName);
    }
}
