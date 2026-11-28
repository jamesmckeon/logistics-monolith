using Throughline.Common.Results;
using Throughline.Modules.MasterData.Domain.Skus;

namespace Throughline.Modules.MasterData.Tests.Domain.Skus;

[Category("Unit")]
internal sealed class CartonAndPalletQuantitiesTests
{
    private static readonly FieldError CartonNotPositive =
        new("Carton quantity must be greater than zero.", "cartonQuantity");

    private static readonly FieldError PalletNotPositive =
        new("Pallet quantity must be greater than zero.", "palletQuantity");

    private static readonly FieldError PalletNotWholeCartons =
        new("Pallet quantity must be a whole number of cartons, more than one carton.", "palletQuantity");

    #region Create

    [TestCase(12, 24)]
    [TestCase(12, 480)]
    [TestCase(1, 2)]
    public void Create_PalletHoldsWholeCartons_ReturnsQuantities(int cartonQuantity, int palletQuantity)
    {
        var actual = CartonAndPalletQuantities.Create(cartonQuantity, palletQuantity);

        Assert.Multiple(() =>
        {
            Assert.That(actual.Succeeded, Is.True);
            Assert.That(actual.Value?.CartonQuantity, Is.EqualTo(cartonQuantity));
            Assert.That(actual.Value?.PalletQuantity, Is.EqualTo(palletQuantity));
        });
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Create_CartonNotPositive_ReturnsCartonErrorOnly(int cartonQuantity)
    {
        var actual = CartonAndPalletQuantities.Create(cartonQuantity, 24);

        Assert.That(actual.Errors, Is.EqualTo(new[] { CartonNotPositive }));
    }

    [TestCase(0)]
    [TestCase(-24)]
    public void Create_PalletNotPositive_ReturnsPalletNotPositiveError(int palletQuantity)
    {
        var actual = CartonAndPalletQuantities.Create(12, palletQuantity);

        Assert.That(actual.Errors, Is.EqualTo(new[] { PalletNotPositive }));
    }

    [Test]
    public void Create_BothNotPositive_ReturnsBothErrors()
    {
        var actual = CartonAndPalletQuantities.Create(0, 0);

        Assert.That(actual.Errors, Is.EquivalentTo(new[] { CartonNotPositive, PalletNotPositive }));
    }

    [TestCase(12, 30)]
    [TestCase(12, 12)]
    [TestCase(12, 6)]
    public void Create_PalletNotMoreThanOneWholeCarton_ReturnsWholeCartonsError(
        int cartonQuantity, int palletQuantity)
    {
        var actual = CartonAndPalletQuantities.Create(cartonQuantity, palletQuantity);

        Assert.Multiple(() =>
        {
            Assert.That(actual.ErrorType, Is.EqualTo(ErrorType.Validation));
            Assert.That(actual.Errors, Is.EqualTo(new[] { PalletNotWholeCartons }));
        });
    }

    #endregion
}
