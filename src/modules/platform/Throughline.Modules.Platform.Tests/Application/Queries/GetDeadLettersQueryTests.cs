using System.Text.Json;
using Moq;
using Throughline.Common.Results;
using Throughline.Modules.Platform.Application.Common;
using Throughline.Modules.Platform.Application.Models;
using Throughline.Modules.Platform.Application.Queries;
using Wolverine;
using Wolverine.Runtime.Serialization;

namespace Throughline.Modules.Platform.Tests.Application.Queries;

[Category("Unit")]
internal sealed class GetDeadLettersQueryTests
{
    private const string MessageType = "Throughline.Modules.Ordering.Contracts.Events.OrderConfirmedIntegrationEvent";
    private const string UnknownSku17 = "The following skus were not found: HFO-UNKNOWN-17";
    private const string UnknownSku244056 = "The following skus were not found: HFO-UNKNOWN-244056";

    private static readonly CancellationTokenSource TokenSource = new();
    private static readonly DateTimeOffset SentAt = new(2025, 11, 21, 15, 40, 3, TimeSpan.Zero);

    private Mock<IDeadLetterStore> _store;
    private GetDeadLettersQuery _sut;
    private static CancellationToken Token => TokenSource.Token;

    [SetUp]
    public void SetUp()
    {
        _store = new Mock<IDeadLetterStore>(MockBehavior.Strict);

        _sut = new GetDeadLettersQuery(_store.Object);
    }

    [Test]
    public async Task GetDeadLetterAsync_DeadLetterExists_ReturnsIt()
    {
        var deadLetter = CreateDeadLetter(new { ownerId = 2 }, SentAt);
        _store.Setup(s => s.GetDeadLetterAsync(deadLetter.Id, Token)).ReturnsAsync(deadLetter);

        var actual = await _sut.GetDeadLetterAsync(deadLetter.Id, Token);

        Assert.Multiple(() =>
        {
            Assert.That(actual.Succeeded, Is.True);
            Assert.That(actual.Value?.DeadLetterId, Is.EqualTo(deadLetter.Id));
            Assert.That(actual.Value?.Message?.GetProperty("ownerId").GetInt32(), Is.EqualTo(2));
        });
    }

    [Test]
    public async Task GetDeadLetterAsync_NoDeadLetterWithId_ReturnsNotFound()
    {
        var deadLetterId = Guid.CreateVersion7();
        _store.Setup(s => s.GetDeadLetterAsync(deadLetterId, Token)).ReturnsAsync((DeadLetterRecord?)null);

        var actual = await _sut.GetDeadLetterAsync(deadLetterId, Token);

        Assert.Multiple(() =>
        {
            Assert.That(actual.Succeeded, Is.False);
            Assert.That(actual.ErrorType, Is.EqualTo(ErrorType.NotFound));
        });
    }

    private void SetupDeadLetters(params DeadLetterRecord[] deadLetters) =>
        _store.Setup(s => s.GetDeadLettersAsync(Token)).ReturnsAsync(deadLetters);

    /// <summary>
    ///     A row as Wolverine stores it: the message's JSON inside an envelope, serialized into the body
    /// </summary>
    private static DeadLetterRecord CreateDeadLetter(object message, DateTimeOffset? sentAt,
        bool? replayable = false, string? exceptionMessage = UnknownSku17)
    {
        var envelope = new Envelope
        {
            Id = Guid.CreateVersion7(),
            MessageType = MessageType,
            ContentType = "application/json",
            Data = JsonSerializer.SerializeToUtf8Bytes(message)
        };

        return new DeadLetterRecord
        {
            Id = envelope.Id,
            Body = EnvelopeSerializer.Serialize(envelope),
            MessageType = MessageType,
            ExceptionType = "Throughline.Common.Events.MissingDependencyException",
            ExceptionMessage = exceptionMessage,
            SentAt = sentAt,
            Replayable = replayable
        };
    }

    #region GetDeadLettersAsync

    [Test]
    public async Task GetDeadLettersAsync_NoDeadLetters_ReturnsEmptyList()
    {
        SetupDeadLetters();

        var actual = await _sut.GetDeadLettersAsync(null, null, Token);

        Assert.Multiple(() =>
        {
            Assert.That(actual.Succeeded, Is.True);
            Assert.That(actual.Value?.DeadLetters, Is.Empty);
        });
    }

    [Test]
    public async Task GetDeadLettersAsync_SentAtDifferent_ReturnsNewestSentFirst()
    {
        var oldest = CreateDeadLetter(new { ownerId = 1 }, SentAt.AddMinutes(-10));
        var newest = CreateDeadLetter(new { ownerId = 1 }, SentAt);
        var middle = CreateDeadLetter(new { ownerId = 1 }, SentAt.AddMinutes(-5));
        SetupDeadLetters(oldest, newest, middle);

        var actual = await _sut.GetDeadLettersAsync(null, null, Token);

        Assert.That(actual.Value?.DeadLetters.Select(d => d.DeadLetterId),
            Is.EqualTo([newest.Id, middle.Id, oldest.Id]));
    }

    [Test]
    public async Task GetDeadLettersAsync_NoSentAt_ReturnsItLast()
    {
        var notSent = CreateDeadLetter(new { ownerId = 1 }, null);
        var sent = CreateDeadLetter(new { ownerId = 1 }, SentAt);
        SetupDeadLetters(notSent, sent);

        var actual = await _sut.GetDeadLettersAsync(null, null, Token);

        Assert.That(actual.Value?.DeadLetters.Select(d => d.DeadLetterId), Is.EqualTo([sent.Id, notSent.Id]));
    }

    [Test]
    public async Task GetDeadLettersAsync_DeadLetterFound_MapsFields()
    {
        var deadLetter = CreateDeadLetter(new { ownerId = 2, orderId = "0193a7c2" }, SentAt, true);
        SetupDeadLetters(deadLetter);

        var actual = await _sut.GetDeadLettersAsync(null, null, Token);

        var model = actual.Value?.DeadLetters.Single();

        Assert.Multiple(() =>
        {
            Assert.That(model?.DeadLetterId, Is.EqualTo(deadLetter.Id));
            Assert.That(model?.SentAt, Is.EqualTo(SentAt));
            Assert.That(model?.MessageType, Is.EqualTo(MessageType));
            Assert.That(model?.ExceptionType, Is.EqualTo(deadLetter.ExceptionType));
            Assert.That(model?.ExceptionMessage, Is.EqualTo(deadLetter.ExceptionMessage));
            Assert.That(model?.ReplayQueued, Is.True);
            Assert.That(model?.Message?.GetProperty("ownerId").GetInt32(), Is.EqualTo(2));
            Assert.That(model?.Message?.GetProperty("orderId").GetString(), Is.EqualTo("0193a7c2"));
        });
    }

    [Test]
    public async Task GetDeadLettersAsync_ReplayableNull_ReplayNotQueued()
    {
        SetupDeadLetters(CreateDeadLetter(new { ownerId = 1 }, SentAt, null));

        var actual = await _sut.GetDeadLettersAsync(null, null, Token);

        Assert.That(actual.Value?.DeadLetters.Single().ReplayQueued, Is.False);
    }

    [Test]
    public async Task GetDeadLettersAsync_OwnerIdGiven_ReturnsOnlyThatOwnersDeadLetters()
    {
        var ownerOne = CreateDeadLetter(new { ownerId = 1 }, SentAt);
        var ownerTwo = CreateDeadLetter(new { ownerId = 2 }, SentAt);
        SetupDeadLetters(ownerOne, ownerTwo);

        var actual = await _sut.GetDeadLettersAsync(2, null, Token);

        Assert.That(actual.Value?.DeadLetters.Select(d => d.DeadLetterId), Is.EqualTo([ownerTwo.Id]));
    }

    [Test]
    public async Task GetDeadLettersAsync_OwnerPropertyPascalCase_MatchesIgnoringCase()
    {
        var deadLetter = CreateDeadLetter(new { OwnerId = 2 }, SentAt);
        SetupDeadLetters(deadLetter);

        var actual = await _sut.GetDeadLettersAsync(2, null, Token);

        Assert.That(actual.Value?.DeadLetters.Select(d => d.DeadLetterId), Is.EqualTo([deadLetter.Id]));
    }

    [Test]
    public async Task GetDeadLettersAsync_OwnerIdGivenAndMessageHasNoOwner_ExcludesIt()
    {
        var owned = CreateDeadLetter(new { ownerId = 2 }, SentAt);
        var unowned = CreateDeadLetter(new { receiptId = "R-1" }, SentAt);
        SetupDeadLetters(owned, unowned);

        var actual = await _sut.GetDeadLettersAsync(2, null, Token);

        Assert.That(actual.Value?.DeadLetters.Select(d => d.DeadLetterId), Is.EqualTo([owned.Id]));
    }

    [Test]
    public async Task GetDeadLettersAsync_NoOwnerId_IncludesMessagesWithoutOwner()
    {
        var owned = CreateDeadLetter(new { ownerId = 2 }, SentAt);
        var unowned = CreateDeadLetter(new { receiptId = "R-1" }, SentAt);
        SetupDeadLetters(owned, unowned);

        var actual = await _sut.GetDeadLettersAsync(null, null, Token);

        Assert.That(actual.Value?.DeadLetters.Select(d => d.DeadLetterId),
            Is.EquivalentTo([owned.Id, unowned.Id]));
    }

    [TestCase("HFO-UNKNOWN-244056")]
    [TestCase("hfo-unknown-244056")]
    [TestCase("SKUS WERE NOT FOUND: HFO-UNKNOWN-244056")]
    [TestCase(" SKUS WERE NOT FOUND: HFO-UNKNOWN-244056 ")]
    public async Task GetDeadLettersAsync_ExceptionMessageContainsText_ReturnsIt(string exceptionMessage)
    {
        var deadLetter = CreateDeadLetter(new { ownerId = 1 }, SentAt, exceptionMessage: UnknownSku244056);
        SetupDeadLetters(deadLetter);

        var actual = await _sut.GetDeadLettersAsync(null, exceptionMessage, Token);

        Assert.That(actual.Value?.DeadLetters.Select(d => d.DeadLetterId), Is.EqualTo([deadLetter.Id]));
    }

    [Test]
    public async Task GetDeadLettersAsync_ExceptionMessageNotContainingText_ExcludesIt()
    {
        var matching = CreateDeadLetter(new { ownerId = 1 }, SentAt, exceptionMessage: UnknownSku244056);
        var other = CreateDeadLetter(new { ownerId = 1 }, SentAt, exceptionMessage: UnknownSku17);
        SetupDeadLetters(matching, other);

        var actual = await _sut.GetDeadLettersAsync(null, " HFO-UNKNOWN-244056 ", Token);

        Assert.That(actual.Value?.DeadLetters.Select(d => d.DeadLetterId), Is.EqualTo([matching.Id]));
    }

    [Test]
    public async Task GetDeadLettersAsync_ExceptionMessageGivenAndDeadLetterHasNone_ExcludesIt()
    {
        var withMessage = CreateDeadLetter(new { ownerId = 1 }, SentAt, exceptionMessage: UnknownSku17);
        var withoutMessage = CreateDeadLetter(new { ownerId = 1 }, SentAt, exceptionMessage: null);
        SetupDeadLetters(withMessage, withoutMessage);

        var actual = await _sut.GetDeadLettersAsync(null, " HFO-UNKNOWN-17 ", Token);

        Assert.That(actual.Value?.DeadLetters.Select(d => d.DeadLetterId), Is.EqualTo([withMessage.Id]));
    }

    [TestCase("")]
    [TestCase("   ")]
    public async Task GetDeadLettersAsync_ExceptionMessageEmptyOrWhitespace_DoesNotFilter(string exceptionMessage)
    {
        var withMessage = CreateDeadLetter(new { ownerId = 1 }, SentAt, exceptionMessage: UnknownSku17);
        var withoutMessage = CreateDeadLetter(new { ownerId = 1 }, SentAt, exceptionMessage: null);
        SetupDeadLetters(withMessage, withoutMessage);

        var actual = await _sut.GetDeadLettersAsync(null, exceptionMessage, Token);

        Assert.That(actual.Value?.DeadLetters.Select(d => d.DeadLetterId),
            Is.EquivalentTo([withMessage.Id, withoutMessage.Id]));
    }

    [Test]
    public async Task GetDeadLettersAsync_OwnerIdAndExceptionMessageGiven_ReturnsOnlyThoseMatchingBoth()
    {
        var both = CreateDeadLetter(new { ownerId = 2 }, SentAt, exceptionMessage: UnknownSku244056);
        var ownerOnly = CreateDeadLetter(new { ownerId = 2 }, SentAt, exceptionMessage: UnknownSku17);
        var messageOnly = CreateDeadLetter(new { ownerId = 3 }, SentAt, exceptionMessage: UnknownSku244056);
        SetupDeadLetters(both, ownerOnly, messageOnly);

        var actual = await _sut.GetDeadLettersAsync(2, " HFO-UNKNOWN-244056 ", Token);

        Assert.That(actual.Value?.DeadLetters.Select(d => d.DeadLetterId), Is.EqualTo([both.Id]));
    }

    #endregion
}