using System.Text.Json;
using Throughline.Modules.Platform.Application.Common;
using Wolverine;
using Wolverine.Runtime.Serialization;

namespace Throughline.Modules.Platform.Tests.Application.Common;

[Category("Unit")]
internal sealed class DeadLetterMessageTests
{
    [Test]
    public void Read_EnvelopeCarriesMessage_ReturnsItsJson()
    {
        var body = CreateBody(JsonSerializer.SerializeToUtf8Bytes(new { ownerId = 2, orderId = "0193a7c2" }));

        var actual = DeadLetterMessage.Read(body);

        Assert.Multiple(() =>
        {
            Assert.That(actual?.GetProperty("ownerId").GetInt32(), Is.EqualTo(2));
            Assert.That(actual?.GetProperty("orderId").GetString(), Is.EqualTo("0193a7c2"));
        });
    }

    [Test]
    public void Read_EnvelopeCarriesNoMessage_ReturnsNull()
    {
        var body = CreateBody([]);

        var actual = DeadLetterMessage.Read(body);

        Assert.That(actual, Is.Null);
    }

    #region ReadOwnerId

    [TestCase("""{ "ownerId": 2 }""")]
    [TestCase("""{ "OwnerId": 2 }""")]
    public void ReadOwnerId_OwnerIdInAnyCase_ReturnsIt(string json)
    {
        var message = JsonSerializer.Deserialize<JsonElement>(json);

        var actual = DeadLetterMessage.ReadOwnerId(message);

        Assert.That(actual, Is.EqualTo(2));
    }

    [TestCase("""{ "receiptId": "R-1" }""")]
    [TestCase("""{ "ownerId": "2" }""")]
    [TestCase("""[ 2 ]""")]
    public void ReadOwnerId_NoWholeNumberOwnerId_ReturnsNull(string json)
    {
        var message = JsonSerializer.Deserialize<JsonElement>(json);

        var actual = DeadLetterMessage.ReadOwnerId(message);

        Assert.That(actual, Is.Null);
    }

    [Test]
    public void ReadOwnerId_NoMessage_ReturnsNull()
    {
        var actual = DeadLetterMessage.ReadOwnerId(null);

        Assert.That(actual, Is.Null);
    }

    #endregion

    /// <summary>
    ///     Serializes an envelope carrying <paramref name="data" /> the way Wolverine stores it in a dead letter's body
    /// </summary>
    private static byte[] CreateBody(byte[] data) =>
        EnvelopeSerializer.Serialize(new Envelope
        {
            Id = Guid.CreateVersion7(),
            MessageType = "Throughline.Modules.Ordering.Contracts.Events.OrderConfirmedIntegrationEvent",
            ContentType = "application/json",
            Data = data
        });
}
