namespace Throughline.Modules.MasterData.Infrastructure.Db.Models;

/// <summary>
///     A row of the item master. A persistence record rather than <see cref="Domain.Skus.Sku" />, whose carton and
///     pallet quantities are one value object but two columns.
/// </summary>
internal sealed class SkuRecord
{
    public Guid SkuId { get; init; }
    public int OwnerId { get; init; }
    public required string Code { get; init; }
    public required string ProductLine { get; init; }
    public bool IsLotTracked { get; init; }
    public bool IsExpirationTracked { get; init; }
    public int CartonQuantity { get; init; }
    public int PalletQuantity { get; init; }

    /// <summary>
    ///     Null only for SKUs added before Throughline recorded who added them and when
    /// </summary>
    public DateTimeOffset? CreatedOn { get; init; }

    /// <inheritdoc cref="CreatedOn" />
    public Guid? CreatedBy { get; init; }
}
