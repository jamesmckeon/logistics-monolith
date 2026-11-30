using Throughline.Common.Results;

namespace Throughline.Modules.MasterData.Application.AddSku;

/// <summary>
///     A SKU to add to the item master. Every field is required; each is nullable so a field left out of the request
///     can be reported as missing rather than read as false or zero.
/// </summary>
internal sealed record AddSkuCommand(
    string? Code,
    string? ProductLine,
    bool? IsLotTracked,
    bool? IsExpirationTracked,
    int? CartonQuantity,
    int? PalletQuantity)
{
    // The request's JSON property names, which field errors name so a screen can place each reason under its field
    public const string CodeField = "code";
    public const string ProductLineField = "productLine";
    public const string IsLotTrackedField = "isLotTracked";
    public const string IsExpirationTrackedField = "isExpirationTracked";
    public const string CartonQuantityField = "cartonQuantity";
    public const string PalletQuantityField = "palletQuantity";

    /// <summary>
    ///     Checks that every required field is present. A blank code or product line counts as missing.
    /// </summary>
    /// <returns>The fields, none of them missing; or a required-field error for each missing one</returns>
    public Result<AddSkuFields> Validate()
    {
        if (this is
            {
                Code: { } code,
                ProductLine: { } productLine,
                IsLotTracked: { } isLotTracked,
                IsExpirationTracked: { } isExpirationTracked,
                CartonQuantity: { } cartonQuantity,
                PalletQuantity: { } palletQuantity
            }
            && !string.IsNullOrWhiteSpace(code)
            && !string.IsNullOrWhiteSpace(productLine))
        {
            return new AddSkuFields(
                code, productLine, isLotTracked, isExpirationTracked, cartonQuantity, palletQuantity);
        }

        var errors = new List<FieldError>();

        if (string.IsNullOrWhiteSpace(Code))
        {
            errors.Add(FieldError.IsRequired(CodeField));
        }

        if (string.IsNullOrWhiteSpace(ProductLine))
        {
            errors.Add(FieldError.IsRequired(ProductLineField));
        }

        if (IsLotTracked is null)
        {
            errors.Add(FieldError.IsRequired(IsLotTrackedField));
        }

        if (IsExpirationTracked is null)
        {
            errors.Add(FieldError.IsRequired(IsExpirationTrackedField));
        }

        if (CartonQuantity is null)
        {
            errors.Add(FieldError.IsRequired(CartonQuantityField));
        }

        if (PalletQuantity is null)
        {
            errors.Add(FieldError.IsRequired(PalletQuantityField));
        }

        return Result<AddSkuFields>.Validation(errors);
    }
}
