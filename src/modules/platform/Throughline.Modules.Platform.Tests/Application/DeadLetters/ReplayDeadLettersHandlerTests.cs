using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Throughline.Common.Results;
using Throughline.Modules.Platform.Application.Common;
using Throughline.Modules.Platform.Application.DeadLetters;

namespace Throughline.Modules.Platform.Tests.Application.DeadLetters;

[Category("Unit")]
internal sealed class ReplayDeadLettersHandlerTests
{
    private static readonly Guid CallerId = new("5d0c6e2a-3f1b-4a7c-8e94-b2a1c3d4e5f6");
    private static readonly Guid FirstId = new("0193a7c2-5b1e-7c3d-9a4f-1e2d3c4b5a69");
    private static readonly Guid SecondId = new("0193a7c3-6c2f-7d4e-8b5a-2f3e4d5c6b7a");
    private static readonly Guid ThirdId = new("0193a7c4-7d3a-7e5f-9c6b-3a4f5e6d7c8b");
    private static readonly CancellationTokenSource TokenSource = new();

    private Mock<IDeadLetterStore> _store;
    private ReplayDeadLettersHandler _sut;

    private static CancellationToken Token => TokenSource.Token;

    [SetUp]
    public void SetUp()
    {
        _store = new Mock<IDeadLetterStore>(MockBehavior.Strict);

        _sut = new ReplayDeadLettersHandler(_store.Object, NullLogger<ReplayDeadLettersHandler>.Instance);
    }

    #region ReplayDeadLettersAsync

    [Test]
    public async Task ReplayDeadLettersAsync_RequestInvalid_ReturnsValidationWithoutMarking()
    {
        var command = new ReplayDeadLettersCommand(null);

        var actual = await _sut.ReplayDeadLettersAsync(CallerId, command, Token);

        Assert.Multiple(() =>
        {
            Assert.That(actual.ErrorType, Is.EqualTo(ErrorType.Validation));
            Assert.That(actual.Errors,
                Is.EqualTo(new[] { new FieldError("deadLetterIds is required.", "deadLetterIds") }));
        });
    }

    [Test]
    public async Task ReplayDeadLettersAsync_SomeIdsNotDeadLetters_ReturnsNotFoundNamingThem()
    {
        Guid[] ids = [FirstId, SecondId, ThirdId];
        SetupMarkForReplay(ids, [FirstId, ThirdId]);

        var actual = await _sut.ReplayDeadLettersAsync(CallerId, new ReplayDeadLettersCommand(ids), Token);

        Assert.Multiple(() =>
        {
            Assert.That(actual.ErrorType, Is.EqualTo(ErrorType.NotFound));
            Assert.That(actual.Errors, Is.EqualTo(new[]
            {
                new FieldError($"Dead letters not found (DEAD_LETTER_NOT_FOUND): {FirstId}, {ThirdId}")
            }));
        });
    }

    [Test]
    public async Task ReplayDeadLettersAsync_EveryIdMarked_ReturnsSuccess()
    {
        Guid[] ids = [FirstId, SecondId];
        SetupMarkForReplay(ids, []);

        var actual = await _sut.ReplayDeadLettersAsync(CallerId, new ReplayDeadLettersCommand(ids), Token);

        Assert.That(actual.Succeeded, Is.True);
    }

    #endregion

    private void SetupMarkForReplay(Guid[] ids, Guid[] missingIds) =>
        _store.Setup(s => s.MarkForReplayAsync(ids, Token)).ReturnsAsync(missingIds);
}
