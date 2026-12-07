using Throughline.Common.Results;
using Throughline.Modules.Platform.Application.DeadLetters;

namespace Throughline.Modules.Platform.Tests.Application.DeadLetters;

[Category("Unit")]
internal sealed class ReplayDeadLettersCommandTests
{
    private const string CountError = "deadLetterIds must contain from 1 to 100 IDs.";

    private static readonly Guid DuplicateId = new("0193a7c2-5b1e-7c3d-9a4f-1e2d3c4b5a69");

    #region Validate

    [Test]
    public void Validate_IdsMissing_ReturnsRequiredError()
    {
        var command = new ReplayDeadLettersCommand(null);

        var actual = command.Validate();

        Assert.Multiple(() =>
        {
            Assert.That(actual.ErrorType, Is.EqualTo(ErrorType.Validation));
            Assert.That(actual.Errors,
                Is.EqualTo(new[] { new FieldError("deadLetterIds is required.", "deadLetterIds") }));
        });
    }

    [TestCase(0)]
    [TestCase(101)]
    public void Validate_CountOutsideOneToHundred_ReturnsCountError(int count)
    {
        var command = new ReplayDeadLettersCommand(CreateIds(count));

        var actual = command.Validate();

        Assert.Multiple(() =>
        {
            Assert.That(actual.ErrorType, Is.EqualTo(ErrorType.Validation));
            Assert.That(actual.Errors, Is.EqualTo(new[] { new FieldError(CountError, "deadLetterIds") }));
        });
    }

    [TestCase(1)]
    [TestCase(100)]
    public void Validate_CountWithinOneToHundred_ReturnsIds(int count)
    {
        var ids = CreateIds(count);
        var command = new ReplayDeadLettersCommand(ids);

        var actual = command.Validate();

        Assert.Multiple(() =>
        {
            Assert.That(actual.Succeeded, Is.True);
            Assert.That(actual.Value, Is.EqualTo(ids));
        });
    }

    [Test]
    public void Validate_IdSentTwice_ReturnsErrorNamingIt()
    {
        var command = new ReplayDeadLettersCommand([DuplicateId, Guid.CreateVersion7(), DuplicateId]);

        var actual = command.Validate();

        Assert.Multiple(() =>
        {
            Assert.That(actual.ErrorType, Is.EqualTo(ErrorType.Validation));
            Assert.That(actual.Errors, Is.EqualTo(new[]
            {
                new FieldError($"deadLetterIds contains these IDs more than once: {DuplicateId}.", "deadLetterIds")
            }));
        });
    }

    [Test]
    public void Validate_TooManyIdsAndIdSentTwice_ReturnsBothErrors()
    {
        var command = new ReplayDeadLettersCommand([..CreateIds(100), DuplicateId, DuplicateId]);

        var actual = command.Validate();

        Assert.That(actual.Errors, Is.EqualTo(new[]
        {
            new FieldError(CountError, "deadLetterIds"),
            new FieldError($"deadLetterIds contains these IDs more than once: {DuplicateId}.", "deadLetterIds")
        }));
    }

    #endregion

    private static Guid[] CreateIds(int count) =>
        Enumerable.Range(0, count).Select(_ => Guid.CreateVersion7()).ToArray();
}
