using Throughline.Common.Models;
using Throughline.Common.Results;

namespace Throughline.Modules.MasterData.Domain.Skus;

/// <summary>
///     How many units (eaches) of a SKU a carton holds and how many a pallet holds. A pallet holds a whole number of
///     cartons, more than one.
/// </summary>
internal sealed class CartonAndPalletQuantities : ValueObject
{
    private CartonAndPalletQuantities(int cartonQuantity, int palletQuantity)
    {
        CartonQuantity = cartonQuantity;
        PalletQuantity = palletQuantity;
    }

    public int CartonQuantity { get; }
    public int PalletQuantity { get; }

    /// <returns>
    ///     The quantities; or every failure found, each naming the parameter at fault as its field
    /// </returns>
    public static Result<CartonAndPalletQuantities> Create(int cartonQuantity, int palletQuantity)
    {
        var errors = new List<FieldError>();

        if (cartonQuantity < 1)
        {
            errors.Add(new("Carton quantity must be greater than zero.", nameof(cartonQuantity)));
        }

        if (palletQuantity < 1)
        {
            errors.Add(new("Pallet quantity must be greater than zero.", nameof(palletQuantity)));
        }
        // Only a valid carton quantity can say whether the pallet holds whole cartons
        else if (cartonQuantity >= 1 && (palletQuantity <= cartonQuantity || palletQuantity % cartonQuantity != 0))
        {
            errors.Add(new("Pallet quantity must be a whole number of cartons, more than one carton.",
                nameof(palletQuantity)));
        }

        return errors.Count > 0
            ? Result<CartonAndPalletQuantities>.Validation(errors)
            : new CartonAndPalletQuantities(cartonQuantity, palletQuantity);
    }

    protected override IEnumerable<object?> GetAtomicValues()
    {
        yield return CartonQuantity;
        yield return PalletQuantity;
    }
}
