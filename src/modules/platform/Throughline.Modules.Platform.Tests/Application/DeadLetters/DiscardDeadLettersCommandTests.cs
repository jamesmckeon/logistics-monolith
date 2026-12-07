using Throughline.Common.Results;
using Throughline.Modules.Platform.Application.DeadLetters;

namespace Throughline.Modules.Platform.Tests.Application.DeadLetters;

[Category("Unit")]
internal sealed class DiscardDeadLettersCommandTests
{
    private const string Reason = "HFO-UNKNOWN-17 isn't a real SKU; owner resubmitted as ref 10442";
    private const string CountError = "deadLetterIds must contain from 1 to 100 IDs.";
    private const string ReasonTooLongError = "reason must be at most 500 characters.";

    private static readonly Guid DeadLetterId = new("0193a7c2-5b1e-7c3d-9a4f-1e2d3c4b5a69");

    #region Validate

    [Test]
    public void Validate_IdsAndReasonValid_ReturnsSuccess()
    {
        var command = new DiscardDeadLettersCommand([DeadLetterId], Reason);

        var actual = command.Validate();

        Assert.That(actual.Succeeded, Is.True);
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Validate_ReasonBlank_ReturnsRequiredError(string reason)
    {
        var command = new DiscardDeadLettersCommand([DeadLetterId], reason);

        var actual = command.Validate();

        Assert.Multiple(() =>
        {
            Assert.That(actual.ErrorType, Is.EqualTo(ErrorType.Validation));
            Assert.That(actual.Errors, Is.EqualTo(new[] { new FieldError("reason is required.", "reason") }));
        });
    }

    [Test]
    public void Validate_ReasonFiveHundredCharacters_ReturnsSuccess()
    {
        var command = new DiscardDeadLettersCommand([DeadLetterId], new string('x', 500));

        var actual = command.Validate();

        Assert.That(actual.Succeeded, Is.True);
    }

    [Test]
    public void Validate_ReasonOverFiveHundredCharacters_ReturnsLengthError()
    {
        var command = new DiscardDeadLettersCommand([DeadLetterId], new string('x', 501));

        var actual = command.Validate();

        Assert.That(actual.Errors, Is.EqualTo(new[] { new FieldError(ReasonTooLongError, "reason") }));
    }

    [Test]
    public void Validate_NoIdsAndReasonTooLong_ReturnsBothErrors()
    {
        var command = new DiscardDeadLettersCommand([], new string('x', 501));

        var actual = command.Validate();

        Assert.That(actual.Errors, Is.EqualTo(new[]
        {
            new FieldError(CountError, "deadLetterIds"),
            new FieldError(ReasonTooLongError, "reason")
        }));
    }

    #endregion
}
