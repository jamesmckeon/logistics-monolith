using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Throughline.Common.Models;
using Throughline.Common.Results;
using Throughline.Modules.Platform.Application.Common;
using Throughline.Modules.Platform.Application.DeadLetters;
using Throughline.Modules.Platform.Application.Models;

namespace Throughline.Modules.Platform.Tests.Application.DeadLetters;

[Category("Unit")]
internal sealed class DiscardDeadLettersHandlerTests
{
    private const string Reason = "HFO-UNKNOWN-17 isn't a real SKU; owner resubmitted as ref 10442";
    private const string MessageType = "Throughline.Modules.Ordering.Contracts.Events.OrderConfirmedIntegrationEvent";

    private static readonly Guid CallerId = new("5d0c6e2a-3f1b-4a7c-8e94-b2a1c3d4e5f6");
    private static readonly Guid FirstId = new("0193a7c2-5b1e-7c3d-9a4f-1e2d3c4b5a69");
    private static readonly Guid SecondId = new("0193a7c3-6c2f-7d4e-8b5a-2f3e4d5c6b7a");
    private static readonly Guid ThirdId = new("0193a7c4-7d3a-7e5f-9c6b-3a4f5e6d7c8b");
    private static readonly DateTimeOffset DiscardedAt = new(2026, 11, 21, 16, 2, 11, TimeSpan.Zero);
    private static readonly CancellationTokenSource TokenSource = new();

    private Mock<IDeadLetterStore> _store;
    private DiscardDeadLettersHandler _sut;

    private static CancellationToken Token => TokenSource.Token;

    [SetUp]
    public void SetUp()
    {
        _store = new Mock<IDeadLetterStore>(MockBehavior.Strict);

        _sut = new DiscardDeadLettersHandler(_store.Object, NullLogger<DiscardDeadLettersHandler>.Instance);
    }

    #region DiscardDeadLettersAsync

    [Test]
    public async Task DiscardDeadLettersAsync_RequestInvalid_ReturnsValidationWithoutDiscarding()
    {
        var command = new DiscardDeadLettersCommand([FirstId], " ");

        var actual = await _sut.DiscardDeadLettersAsync(CallerId, command, Token);

        Assert.Multiple(() =>
        {
            Assert.That(actual.ErrorType, Is.EqualTo(ErrorType.Validation));
            Assert.That(actual.Errors, Is.EqualTo(new[] { new FieldError("reason is required.", "reason") }));
        });
    }

    [Test]
    public async Task DiscardDeadLettersAsync_SomeIdsNotFound_ReturnsNotFoundNamingOnlyThem()
    {
        Guid[] ids = [FirstId, SecondId, ThirdId];
        var startedAt = AppDateTime.Now;
        SetupDiscard(ids, startedAt, DiscardOutcome.Refused([FirstId, ThirdId], [SecondId], []));

        var actual = await _sut.DiscardDeadLettersAsync(CallerId, new DiscardDeadLettersCommand(ids, Reason), Token);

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
    public async Task DiscardDeadLettersAsync_AlreadyDiscardedAndReplayQueued_ReturnsConflictNamingBoth()
    {
        Guid[] ids = [FirstId, SecondId, ThirdId];
        var startedAt = AppDateTime.Now;
        SetupDiscard(ids, startedAt, DiscardOutcome.Refused([], [FirstId, ThirdId], [SecondId]));

        var actual = await _sut.DiscardDeadLettersAsync(CallerId, new DiscardDeadLettersCommand(ids, Reason), Token);

        Assert.Multiple(() =>
        {
            Assert.That(actual.ErrorType, Is.EqualTo(ErrorType.Conflict));
            Assert.That(actual.Errors, Is.EqualTo(new[]
            {
                new FieldError($"Dead letters already discarded (ALREADY_DISCARDED): {FirstId}, {ThirdId}"),
                new FieldError($"Dead letters marked for replay (REPLAY_QUEUED): {SecondId}")
            }));
        });
    }

    [Test]
    public async Task DiscardDeadLettersAsync_EveryIdDiscarded_ReturnsTheDiscards()
    {
        Guid[] ids = [FirstId, SecondId];
        var startedAt = AppDateTime.Now;
        SetupDiscard(ids, startedAt, DiscardOutcome.Discarded([CreateDiscard(FirstId, 2), CreateDiscard(SecondId, null)]));

        var actual = await _sut.DiscardDeadLettersAsync(CallerId, new DiscardDeadLettersCommand(ids, Reason), Token);

        Assert.That(actual.Value?.Discards, Is.EqualTo(new[]
        {
            new DiscardedDeadLetterModel(FirstId, MessageType, 2, DiscardedAt),
            new DiscardedDeadLetterModel(SecondId, MessageType, null, DiscardedAt)
        }));
    }

    #endregion

    /// <summary>
    ///     Sets up the store's discard of <paramref name="ids" /> by this caller, with this reason, at a time no
    ///     earlier than <paramref name="startedAt" />, the clock read just before the handler runs
    /// </summary>
    private void SetupDiscard(Guid[] ids, AppDateTime startedAt, DiscardOutcome outcome) =>
        _store.Setup(s => s.DiscardAsync(
                ids,
                Reason,
                CallerId,
                It.Is<AppDateTime>(d => d.Value >= startedAt.Value && d.Value <= AppDateTime.Now.Value),
                Token))
            .ReturnsAsync(outcome);

    private static DiscardRecord CreateDiscard(Guid deadLetterId, int? ownerId) =>
        new()
        {
            DeadLetterId = deadLetterId,
            DiscardedAt = DiscardedAt,
            DiscardedBy = CallerId,
            Reason = Reason,
            OwnerId = ownerId,
            MessageType = MessageType
        };
}
