using Throughline.Common.Models;

namespace Throughline.Modules.MasterData.Domain.Skus;

/// <summary>
///     A SKU in the item master: the source of truth for the SKU, which Receiving and Inventory copy
/// </summary>
internal sealed class Sku : Entity<Guid>
{
    /// <param name="productLine">One of the owner's product line codes, exactly as the item master stores it</param>
    /// <param name="createdBy">The Entra object ID (<c>oid</c>) of the caller who added the SKU</param>
    public Sku(
        Guid id,
        int ownerId,
        SkuCode code,
        string productLine,
        bool isLotTracked,
        bool isExpirationTracked,
        CartonAndPalletQuantities quantities,
        NonFutureDateTime createdOn,
        Guid createdBy) : base(id)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(productLine);
        ArgumentNullException.ThrowIfNull(quantities);
        ArgumentNullException.ThrowIfNull(createdOn);

        OwnerId = ownerId;
        Code = code;
        ProductLine = productLine;
        IsLotTracked = isLotTracked;
        IsExpirationTracked = isExpirationTracked;
        Quantities = quantities;
        CreatedOn = createdOn;
        CreatedBy = createdBy;
    }

    public int OwnerId { get; }
    public SkuCode Code { get; }
    public string ProductLine { get; }
    public bool IsLotTracked { get; }
    public bool IsExpirationTracked { get; }
    public CartonAndPalletQuantities Quantities { get; }
    public NonFutureDateTime CreatedOn { get; }
    public Guid CreatedBy { get; }
}
