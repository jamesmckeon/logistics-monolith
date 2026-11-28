using Throughline.Common.Results;
using Throughline.Modules.MasterData.Application.AddSku;

namespace Throughline.Modules.MasterData.Tests.Application.AddSku;

[Category("Unit")]
internal sealed class AddSkuCommandTests
{
    #region Validate

    [Test]
    public void Validate_EveryFieldPresent_ReturnsFields()
    {
        var command = new AddSkuCommand(" hf-20417 ", "outerwear", true, false, 12, 480);

        var actual = command.Validate();

        Assert.Multiple(() =>
        {
            Assert.That(actual.Succeeded, Is.True);
            Assert.That(actual.Value,
                Is.EqualTo(new AddSkuFields(" hf-20417 ", "outerwear", true, false, 12, 480)));
        });
    }

    [Test]
    public void Validate_EveryFieldMissing_ReturnsRequiredErrorForEachField()
    {
        var command = new AddSkuCommand(null, null, null, null, null, null);

        var actual = command.Validate();

        Assert.Multiple(() =>
        {
            Assert.That(actual.ErrorType, Is.EqualTo(ErrorType.Validation));
            Assert.That(actual.Errors, Is.EquivalentTo(new[]
            {
                new FieldError("code is required.", "code"),
                new FieldError("productLine is required.", "productLine"),
                new FieldError("isLotTracked is required.", "isLotTracked"),
                new FieldError("isExpirationTracked is required.", "isExpirationTracked"),
                new FieldError("cartonQuantity is required.", "cartonQuantity"),
                new FieldError("palletQuantity is required.", "palletQuantity")
            }));
        });
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Validate_CodeBlank_ReturnsCodeRequired(string code)
    {
        var command = new AddSkuCommand(code, "OUTERWEAR", true, false, 12, 480);

        var actual = command.Validate();

        Assert.That(actual.Errors, Is.EqualTo(new[] { new FieldError("code is required.", "code") }));
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Validate_ProductLineBlank_ReturnsProductLineRequired(string productLine)
    {
        var command = new AddSkuCommand("HF-20417", productLine, true, false, 12, 480);

        var actual = command.Validate();

        Assert.That(actual.Errors,
            Is.EqualTo(new[] { new FieldError("productLine is required.", "productLine") }));
    }

    #endregion
}
