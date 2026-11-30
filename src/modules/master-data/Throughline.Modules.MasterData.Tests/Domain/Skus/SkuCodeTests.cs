using Throughline.Common.Results;
using Throughline.Modules.MasterData.Domain.Skus;

namespace Throughline.Modules.MasterData.Tests.Domain.Skus;

[Category("Unit")]
internal sealed class SkuCodeTests
{
    private const string LengthError = "SKU code must be 50 characters or fewer.";
    private const string CharacterError = "SKU code may contain only letters, digits and hyphens.";

    #region Create

    [TestCase("HF-20417", "HF-20417")]
    [TestCase("  hf-20417 ", "HF-20417")]
    [TestCase("Hf-2O417", "HF-2O417")]
    public void Create_ValidCode_ReturnsUpperCaseWithoutSurroundingSpaces(string code, string expected)
    {
        var actual = SkuCode.Create(code);

        Assert.Multiple(() =>
        {
            Assert.That(actual.Succeeded, Is.True);
            Assert.That(actual.Value?.Value, Is.EqualTo(expected));
        });
    }

    [Test]
    public void Create_FiftyCharactersWithSurroundingSpaces_Succeeds()
    {
        var code = $" {new string('A', 50)} ";

        var actual = SkuCode.Create(code);

        Assert.That(actual.Succeeded, Is.True);
    }

    [Test]
    public void Create_FiftyOneCharacters_ReturnsLengthErrorOnCode()
    {
        var actual = SkuCode.Create(new string('A', 51));

        Assert.Multiple(() =>
        {
            Assert.That(actual.ErrorType, Is.EqualTo(ErrorType.Validation));
            Assert.That(actual.Errors, Is.EqualTo(new[] { new FieldError(LengthError, "code") }));
        });
    }

    [TestCase("HF 20417")]
    [TestCase("HF_20417")]
    [TestCase("HF.20417")]
    [TestCase("HFÉ-1")]
    [TestCase("HFı-1")]
    public void Create_CharacterNotLetterDigitOrHyphen_ReturnsCharacterErrorOnCode(string code)
    {
        var actual = SkuCode.Create(code);

        Assert.Multiple(() =>
        {
            Assert.That(actual.ErrorType, Is.EqualTo(ErrorType.Validation));
            Assert.That(actual.Errors, Is.EqualTo(new[] { new FieldError(CharacterError, "code") }));
        });
    }

    [Test]
    public void Create_TooLongAndBadCharacter_ReturnsBothErrors()
    {
        var actual = SkuCode.Create(new string('_', 51));

        Assert.That(actual.Errors, Is.EquivalentTo(new[]
        {
            new FieldError(LengthError, "code"),
            new FieldError(CharacterError, "code")
        }));
    }

    #endregion
}
