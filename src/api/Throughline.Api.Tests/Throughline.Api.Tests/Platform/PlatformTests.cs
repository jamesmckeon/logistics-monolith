using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Throughline.Api.Tests.Common;
using Throughline.Api.Tests.Common.Auth;
using Throughline.Common.Presentation.Auth;
using Throughline.Modules.Ordering.Contracts.Events;
using Throughline.Modules.Ordering.Contracts.Models;
using Throughline.Modules.Platform.Application.DeadLetters;
using Throughline.Modules.Platform.Application.Models;
using Throughline.Modules.Platform.Infrastructure.Db;
using Throughline.Modules.Platform.Presentation;
using Wolverine;
using Wolverine.Runtime;
using Wolverine.Runtime.Serialization;

namespace Throughline.Api.Tests.Platform;

[Category("Integration")]
internal sealed class PlatformTests : IntegrationTestsBase<PlatformDbContext>
{
    private const string DeadLettersUri = PlatformExtensions.PlatformRoute + "/dead-letters";
    private const string ReplaysUri = DeadLettersUri + "/replays";
    private const string DiscardsUri = DeadLettersUri + "/discards";
    private const string ExceptionType = "Throughline.Common.Events.MissingDependencyException";
    private const string Reason = "HFO-UNKNOWN-17 isn't a real SKU; owner resubmitted as ref 10442";
    private const string UnknownSku17 = "The following skus were not found: HFO-UNKNOWN-17";
    private const string UnknownSku244056 = "The following skus were not found: HFO-UNKNOWN-244056";

    private static readonly DateTimeOffset SentAt = new(2025, 11, 21, 15, 40, 3, TimeSpan.Zero);

    [Test]
    public async Task GetDeadLetters_DeadLetterStored_ReturnsItWithItsMessage()
    {
        var deadLetterId = await InsertDeadLetterAsync(OrderConfirmed(2));
        using var request = CreateRequest(DeadLettersUri, ThroughlineRoles.ApplicationSupport);

        var response = await _client.SendAsync(request);
        var list = await response.Content.ReadFromJsonAsync<ListModel<DeadLetterModel>>();

        var model = list?.Items.Single(d => d.DeadLetterId == deadLetterId);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(model?.SentAt, Is.EqualTo(SentAt));
            Assert.That(model?.MessageType, Is.EqualTo(typeof(OrderConfirmedIntegrationEvent).FullName));
            Assert.That(model?.ExceptionType, Is.EqualTo(ExceptionType));
            Assert.That(model?.ReplayQueued, Is.False);
            Assert.That(model?.Message?.GetProperty("ownerId").GetInt32(), Is.EqualTo(2));
        });
    }

    [Test]
    public async Task GetDeadLetters_OwnerIdGiven_ReturnsOnlyThatOwnersDeadLetters()
    {
        var ownerTwo = await InsertDeadLetterAsync(OrderConfirmed(2));
        var ownerThree = await InsertDeadLetterAsync(OrderConfirmed(3));
        using var request = CreateRequest($"{DeadLettersUri}?ownerId=2", ThroughlineRoles.ApplicationSupport);

        var response = await _client.SendAsync(request);
        var list = await response.Content.ReadFromJsonAsync<ListModel<DeadLetterModel>>();

        var ids = list?.Items.Select(d => d.DeadLetterId).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(ids, Does.Contain(ownerTwo));
            Assert.That(ids, Does.Not.Contain(ownerThree));
        });
    }

    [Test]
    public async Task GetDeadLetters_OwnerIdAndExceptionMessageGiven_ReturnsOnlyThoseMatchingBoth()
    {
        var both = await InsertDeadLetterAsync(OrderConfirmed(2), UnknownSku244056);
        var ownerOnly = await InsertDeadLetterAsync(OrderConfirmed(2), UnknownSku17);
        var messageOnly = await InsertDeadLetterAsync(OrderConfirmed(3), UnknownSku244056);
        using var request = CreateRequest($"{DeadLettersUri}?ownerId=2&exceptionMessage=HFO-UNKNOWN-244056",
            ThroughlineRoles.ApplicationSupport);

        var response = await _client.SendAsync(request);
        var list = await response.Content.ReadFromJsonAsync<ListModel<DeadLetterModel>>();

        var ids = list?.Items.Select(d => d.DeadLetterId).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(ids, Does.Contain(both));
            Assert.That(ids, Does.Not.Contain(ownerOnly));
            Assert.That(ids, Does.Not.Contain(messageOnly));
        });
    }

    [Test]
    public async Task GetDeadLetters_NoToken_ReturnsUnauthorized()
    {
        var response = await _client.GetAsync(DeadLettersUri);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task GetDeadLetters_NotInApplicationSupportRole_ReturnsForbidden()
    {
        // Passes the owner check (header and matching owner role), so only the missing ApplicationSupport role
        // can be what forbids it
        using var request = CreateRequest(HttpMethod.Get, DeadLettersUri, 1, ThroughlineRoles.OutboundPlanning,
            ThroughlineRoles.OwnerRole(1));

        var response = await _client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task GetDeadLetters_OwnerIdNotANumber_ReturnsProblemDetails()
    {
        using var request = CreateRequest($"{DeadLettersUri}?ownerId=abc", ThroughlineRoles.ApplicationSupport);

        var response = await _client.SendAsync(request);
        var details = await response.Content.ReadFromJsonAsync<ProblemDetails>();

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(details?.Status, Is.EqualTo(StatusCodes.Status400BadRequest));
        });
    }

    [Test]
    public async Task GetDeadLetter_DeadLetterStored_ReturnsIt()
    {
        var deadLetterId = await InsertDeadLetterAsync(OrderConfirmed(2));
        using var request = CreateRequest($"{DeadLettersUri}/{deadLetterId}", ThroughlineRoles.ApplicationSupport);

        var response = await _client.SendAsync(request);
        var model = await response.Content.ReadFromJsonAsync<DeadLetterModel>();

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(model?.DeadLetterId, Is.EqualTo(deadLetterId));
        });
    }

    [Test]
    public async Task GetDeadLetter_NoDeadLetterWithId_ReturnsNotFound()
    {
        using var request = CreateRequest($"{DeadLettersUri}/{Guid.CreateVersion7()}",
            ThroughlineRoles.ApplicationSupport);

        var response = await _client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    #region ReplayDeadLetters

    // Reads the flag straight after the call rather than waiting for Wolverine to move the dead letter back, because
    // that's simpler and quicker: the move is Wolverine's own, documented behaviour. Wolverine's durability agent runs
    // in this host and moves marked dead letters every 5 seconds, so it could move one in the few milliseconds between
    // the call and the read, and this test would fail. If that starts happening, rewrite the test end to end: build
    // Inventory's schema and wait, in a tracked session, for the replayed message to be handled.
    [Test]
    public async Task ReplayDeadLetters_EveryIdIsDeadLetter_ReturnsAcceptedAndMarksThem()
    {
        var first = await InsertDeadLetterAsync(OrderConfirmed(2));
        var second = await InsertDeadLetterAsync(OrderConfirmed(3));
        using var request = CreateReplayRequest([first, second], ThroughlineRoles.ApplicationSupport);

        var response = await _client.SendAsync(request);
        var firstReplayable = await GetReplayableAsync(first);
        var secondReplayable = await GetReplayableAsync(second);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
            Assert.That(firstReplayable, Is.True);
            Assert.That(secondReplayable, Is.True);
        });
    }

    [Test]
    public async Task ReplayDeadLetters_OneIdNotDeadLetter_ReturnsNotFoundAndMarksNone()
    {
        var deadLetterId = await InsertDeadLetterAsync(OrderConfirmed(2));
        var missingId = Guid.CreateVersion7();
        using var request = CreateReplayRequest([deadLetterId, missingId], ThroughlineRoles.ApplicationSupport);

        var response = await _client.SendAsync(request);
        var details = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        var replayable = await GetReplayableAsync(deadLetterId);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(details?.Detail,
                Is.EqualTo($"Dead letters not found ({DeadLetterErrorCodes.DeadLetterNotFound}): {missingId}"));
            Assert.That(replayable, Is.False);
        });
    }

    [Test]
    public async Task ReplayDeadLetters_NoToken_ReturnsUnauthorized()
    {
        using var content = JsonContent.Create(new ReplayDeadLettersCommand([Guid.CreateVersion7()]));

        var response = await _client.PostAsync(ReplaysUri, content);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task ReplayDeadLetters_NotInApplicationSupportRole_ReturnsForbidden()
    {
        // Passes the owner check (header and matching owner role), so only the missing ApplicationSupport role
        // can be what forbids it
        using var request = CreateRequest(HttpMethod.Post, ReplaysUri, 1, ThroughlineRoles.OutboundPlanning,
            ThroughlineRoles.OwnerRole(1));
        request.Content = JsonContent.Create(new ReplayDeadLettersCommand([Guid.CreateVersion7()]));

        var response = await _client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    #endregion

    #region DiscardDeadLetters

    [Test]
    public async Task DiscardDeadLetters_EveryIdIsDeadLetter_ReturnsCreatedAndMovesThem()
    {
        var owned = await InsertDeadLetterAsync(OrderConfirmed(2));
        var unowned = await InsertDeadLetterAsync(new { receiptId = "R-1" });
        using var request = CreateDiscardRequest([owned, unowned], ThroughlineRoles.ApplicationSupport);

        var response = await _client.SendAsync(request);
        var result = await response.Content.ReadFromJsonAsync<ListModel<DiscardedDeadLetterModel>>();
        var ownedDiscard = await GetDiscardAsync(owned);
        var unownedDiscard = await GetDiscardAsync(unowned);
        var ownedRemains = await DeadLetterExistsAsync(owned);
        var unownedRemains = await DeadLetterExistsAsync(unowned);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            Assert.That(response.Headers.Location, Is.Null);
            Assert.That(result?.Items.Select(d => (d.DeadLetterId, d.OwnerId)),
                Is.EquivalentTo(new (Guid, int?)[] { (owned, 2), (unowned, null) }));
            Assert.That(ownedDiscard, Is.EqualTo(new DiscardRow(Reason, TestTokens.CallerId, 2, 2, "local://inventory/")));
            Assert.That(unownedDiscard?.OwnerId, Is.Null);
            Assert.That(ownedRemains, Is.False);
            Assert.That(unownedRemains, Is.False);
        });
    }

    [Test]
    public async Task DiscardDeadLetters_OneIdNotDeadLetter_ReturnsNotFoundAndDiscardsNone()
    {
        var deadLetterId = await InsertDeadLetterAsync(OrderConfirmed(2));
        var missingId = Guid.CreateVersion7();
        using var request = CreateDiscardRequest([deadLetterId, missingId], ThroughlineRoles.ApplicationSupport);

        var response = await _client.SendAsync(request);
        var details = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        var remains = await DeadLetterExistsAsync(deadLetterId);
        var discard = await GetDiscardAsync(deadLetterId);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(details?.Detail,
                Is.EqualTo($"Dead letters not found ({DeadLetterErrorCodes.DeadLetterNotFound}): {missingId}"));
            Assert.That(remains, Is.True);
            Assert.That(discard, Is.Null);
        });
    }

    [Test]
    public async Task DiscardDeadLetters_IdAlreadyDiscarded_ReturnsConflict()
    {
        var deadLetterId = await InsertDeadLetterAsync(OrderConfirmed(2));
        using var first = CreateDiscardRequest([deadLetterId], ThroughlineRoles.ApplicationSupport);
        using var second = CreateDiscardRequest([deadLetterId], ThroughlineRoles.ApplicationSupport);
        await _client.SendAsync(first);

        var response = await _client.SendAsync(second);
        var details = await response.Content.ReadFromJsonAsync<ProblemDetails>();

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(details?.Detail, Is.EqualTo(
                $"Dead letters already discarded ({DeadLetterErrorCodes.AlreadyDiscarded}): {deadLetterId}"));
        });
    }

    // Wolverine's durability agent runs in this host and moves marked dead letters back every 5 seconds, so it could
    // move this one between the insert and the call, and the call would get a 404. See the replay test above.
    [Test]
    public async Task DiscardDeadLetters_IdMarkedForReplay_ReturnsConflictAndDiscardsNone()
    {
        var deadLetterId = await InsertDeadLetterAsync(OrderConfirmed(2), replayable: true);
        using var request = CreateDiscardRequest([deadLetterId], ThroughlineRoles.ApplicationSupport);

        var response = await _client.SendAsync(request);
        var details = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        var discard = await GetDiscardAsync(deadLetterId);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(details?.Detail, Is.EqualTo(
                $"Dead letters marked for replay ({DeadLetterErrorCodes.ReplayQueued}): {deadLetterId}"));
            Assert.That(discard, Is.Null);
        });
    }

    [Test]
    public async Task DiscardDeadLetters_TwoCallsAtOnce_OneDiscardsAndOtherConflicts()
    {
        var deadLetterId = await InsertDeadLetterAsync(OrderConfirmed(2));
        using var first = CreateDiscardRequest([deadLetterId], ThroughlineRoles.ApplicationSupport);
        using var second = CreateDiscardRequest([deadLetterId], ThroughlineRoles.ApplicationSupport);

        var responses = await Task.WhenAll(_client.SendAsync(first), _client.SendAsync(second));

        Assert.That(responses.Select(r => r.StatusCode),
            Is.EquivalentTo(new[] { HttpStatusCode.Created, HttpStatusCode.Conflict }));
    }

    [Test]
    public async Task DiscardDeadLetters_SavingDiscardFails_KeepsDeadLetter()
    {
        // A discard row with the dead letter's ID already in place makes saving the new discard fail
        var deadLetterId = await InsertDeadLetterAsync(OrderConfirmed(2));
        await InsertDiscardAsync(deadLetterId, SentAt, 2);
        using var request = CreateDiscardRequest([deadLetterId], ThroughlineRoles.ApplicationSupport);

        var response = await _client.SendAsync(request);
        var remains = await DeadLetterExistsAsync(deadLetterId);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError));
            Assert.That(remains, Is.True);
        });
    }

    [Test]
    public async Task DiscardDeadLetters_NoToken_ReturnsUnauthorized()
    {
        using var content = JsonContent.Create(new DiscardDeadLettersCommand([Guid.CreateVersion7()], Reason));

        var response = await _client.PostAsync(DiscardsUri, content);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task DiscardDeadLetters_NotInApplicationSupportRole_ReturnsForbidden()
    {
        // Passes the owner check (header and matching owner role), so only the missing ApplicationSupport role
        // can be what forbids it
        using var request = CreateRequest(HttpMethod.Post, DiscardsUri, 1, ThroughlineRoles.OutboundPlanning,
            ThroughlineRoles.OwnerRole(1));
        request.Content = JsonContent.Create(new DiscardDeadLettersCommand([Guid.CreateVersion7()], Reason));

        var response = await _client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    #endregion

    #region GetDiscards

    [Test]
    public async Task GetDiscards_NoOwnerGiven_ReturnsEveryDiscardNewestFirst()
    {
        var older = Guid.CreateVersion7();
        var newer = Guid.CreateVersion7();
        await InsertDiscardAsync(older, SentAt.AddHours(1), 2);
        await InsertDiscardAsync(newer, SentAt.AddHours(2), null);
        using var request = CreateRequest(DiscardsUri, ThroughlineRoles.ApplicationSupport);

        var response = await _client.SendAsync(request);
        var list = await response.Content.ReadFromJsonAsync<ListModel<DiscardModel>>();

        // Other tests in the class add discards too, so only these two are compared
        var ids = list?.Items.Select(d => d.DeadLetterId).Where(id => id == older || id == newer).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(ids, Is.EqualTo(new[] { newer, older }));
        });
    }

    [Test]
    public async Task GetDiscards_OwnerIdGiven_ReturnsOnlyThatOwnersDiscards()
    {
        var ownerTwo = Guid.CreateVersion7();
        var ownerThree = Guid.CreateVersion7();
        var unowned = Guid.CreateVersion7();
        await InsertDiscardAsync(ownerTwo, SentAt, 2);
        await InsertDiscardAsync(ownerThree, SentAt, 3);
        await InsertDiscardAsync(unowned, SentAt, null);
        using var request = CreateRequest($"{DiscardsUri}?ownerId=2", ThroughlineRoles.ApplicationSupport);

        var response = await _client.SendAsync(request);
        var list = await response.Content.ReadFromJsonAsync<ListModel<DiscardModel>>();

        var ids = list?.Items.Select(d => d.DeadLetterId).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(ids, Does.Contain(ownerTwo));
            Assert.That(ids, Does.Not.Contain(ownerThree));
            Assert.That(ids, Does.Not.Contain(unowned));
        });
    }

    [Test]
    public async Task GetDiscards_NoToken_ReturnsUnauthorized()
    {
        var response = await _client.GetAsync(DiscardsUri);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task GetDiscards_NotInApplicationSupportRole_ReturnsForbidden()
    {
        // Passes the owner check (header and matching owner role), so only the missing ApplicationSupport role
        // can be what forbids it
        using var request = CreateRequest(HttpMethod.Get, DiscardsUri, 1, ThroughlineRoles.OutboundPlanning,
            ThroughlineRoles.OwnerRole(1));

        var response = await _client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    #endregion

    [Test]
    public async Task GetDiscard_DeadLetterDiscarded_ReturnsItWithItsDetails()
    {
        var deadLetterId = await InsertDeadLetterAsync(OrderConfirmed(2));
        using var discard = CreateDiscardRequest([deadLetterId], ThroughlineRoles.ApplicationSupport);
        await _client.SendAsync(discard);
        using var request = CreateRequest($"{DiscardsUri}/{deadLetterId}", ThroughlineRoles.ApplicationSupport);

        var response = await _client.SendAsync(request);
        var model = await response.Content.ReadFromJsonAsync<DiscardModel>();

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(model?.DeadLetterId, Is.EqualTo(deadLetterId));
            Assert.That(model?.DiscardedBy, Is.EqualTo(TestTokens.CallerId));
            Assert.That(model?.Reason, Is.EqualTo(Reason));
            Assert.That(model?.OwnerId, Is.EqualTo(2));
            Assert.That(model?.MessageType, Is.EqualTo(typeof(OrderConfirmedIntegrationEvent).FullName));
            Assert.That(model?.ExceptionType, Is.EqualTo(ExceptionType));
            Assert.That(model?.ExceptionMessage, Is.EqualTo(UnknownSku17));
            Assert.That(model?.SentAt, Is.EqualTo(SentAt));
            Assert.That(model?.ReceivedAt, Is.EqualTo("local://inventory/"));
            Assert.That(model?.Source, Is.EqualTo("throughline-api"));
            Assert.That(model?.Message?.GetProperty("ownerId").GetInt32(), Is.EqualTo(2));
        });
    }

    [Test]
    public async Task GetDiscard_NoDiscardWithId_ReturnsNotFound()
    {
        var deadLetterId = Guid.CreateVersion7();
        using var request = CreateRequest($"{DiscardsUri}/{deadLetterId}", ThroughlineRoles.ApplicationSupport);

        var response = await _client.SendAsync(request);
        var details = await response.Content.ReadFromJsonAsync<ProblemDetails>();

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(details?.Detail,
                Is.EqualTo($"Discard not found ({DeadLetterErrorCodes.DiscardNotFound}): {deadLetterId}"));
        });
    }

    /// <summary>
    ///     Builds a GET request with a signed token for a caller holding the given roles. Platform's endpoints
    ///     aren't owner-scoped, so the request names no owner.
    /// </summary>
    private static HttpRequestMessage CreateRequest(string uri, params string[] roles)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create(roles));

        return request;
    }

    /// <summary>
    ///     Builds a replay request for the given dead letters, with a signed token for a caller holding the given roles
    /// </summary>
    private static HttpRequestMessage CreateReplayRequest(Guid[] deadLetterIds, params string[] roles)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, ReplaysUri)
        {
            Content = JsonContent.Create(new ReplayDeadLettersCommand(deadLetterIds))
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create(roles));

        return request;
    }

    /// <summary>
    ///     Builds a discard request for the given dead letters, with <see cref="Reason" /> and a signed token for a
    ///     caller holding the given roles
    /// </summary>
    private static HttpRequestMessage CreateDiscardRequest(Guid[] deadLetterIds, params string[] roles)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, DiscardsUri)
        {
            Content = JsonContent.Create(new DiscardDeadLettersCommand(deadLetterIds, Reason))
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create(roles));

        return request;
    }

    private static OrderConfirmedIntegrationEvent OrderConfirmed(int ownerId) =>
        new(ownerId, Guid.CreateVersion7(), SentAt, [new OrderLineEventModel("HFO-UNKNOWN-17", 1)], TestTokens.CallerId);

    /// <summary>
    ///     Writes a dead letter the way Wolverine stores one: the envelope, with the message serialized by
    ///     Wolverine's default serializer, serialized into <c>body</c>
    /// </summary>
    /// <returns>The dead letter's ID</returns>
    private async Task<Guid> InsertDeadLetterAsync(
        object message, string exceptionMessage = UnknownSku17, bool replayable = false)
    {
        var serializer = _testFactory.Services.GetRequiredService<IWolverineRuntime>().Options.DefaultSerializer;
        var messageType = message.GetType().FullName
                          ?? throw new InvalidOperationException("The message type has no name.");

        var envelope = new Envelope(message)
        {
            Id = Guid.CreateVersion7(),
            MessageType = messageType,
            ContentType = serializer.ContentType,
            SentAt = SentAt,
            Source = "throughline-api"
        };
        envelope.Data = serializer.Write(envelope);

        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO wolverine.wolverine_dead_letters
                (id, execution_time, body, message_type, received_at, source, exception_type, exception_message,
                 sent_at, replayable)
            VALUES (@id, NULL, @body, @messageType, @receivedAt, @source, @exceptionType, @exceptionMessage,
                    @sentAt, @replayable)
            """, connection);
        command.Parameters.AddWithValue("id", envelope.Id);
        command.Parameters.AddWithValue("body", EnvelopeSerializer.Serialize(envelope));
        command.Parameters.AddWithValue("messageType", messageType);
        command.Parameters.AddWithValue("receivedAt", "local://inventory/");
        command.Parameters.AddWithValue("source", "throughline-api");
        command.Parameters.AddWithValue("exceptionType", ExceptionType);
        command.Parameters.AddWithValue("exceptionMessage", exceptionMessage);
        command.Parameters.AddWithValue("sentAt", SentAt);
        command.Parameters.AddWithValue("replayable", replayable);
        await command.ExecuteNonQueryAsync();

        return envelope.Id;
    }

    /// <summary>
    ///     The dead letter's <c>replayable</c> flag, read straight from Wolverine's table
    /// </summary>
    private async Task<bool?> GetReplayableAsync(Guid deadLetterId)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT replayable FROM wolverine.wolverine_dead_letters WHERE id = @id", connection);
        command.Parameters.AddWithValue("id", deadLetterId);

        return await command.ExecuteScalarAsync() as bool?;
    }

    private async Task<bool> DeadLetterExistsAsync(Guid deadLetterId)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT EXISTS (SELECT 1 FROM wolverine.wolverine_dead_letters WHERE id = @id)", connection);
        command.Parameters.AddWithValue("id", deadLetterId);

        return await command.ExecuteScalarAsync() is true;
    }

    /// <summary>
    ///     The discard of the dead letter, read straight from the discards table; null when there's none
    /// </summary>
    private async Task<DiscardRow?> GetDiscardAsync(Guid deadLetterId)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT reason, discarded_by, owner_id, (message ->> 'ownerId')::integer, received_at
            FROM platform.dead_letter_discards WHERE dead_letter_id = @id
            """, connection);
        command.Parameters.AddWithValue("id", deadLetterId);
        await using var reader = await command.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
        {
            return null;
        }

        return new DiscardRow(
            reader.GetString(0),
            reader.GetGuid(1),
            await reader.IsDBNullAsync(2) ? null : reader.GetInt32(2),
            await reader.IsDBNullAsync(3) ? null : reader.GetInt32(3),
            await reader.IsDBNullAsync(4) ? null : reader.GetString(4));
    }

    /// <summary>
    ///     Writes a discard straight into the discards table, with only its required columns and its owner
    /// </summary>
    private async Task InsertDiscardAsync(Guid deadLetterId, DateTimeOffset discardedAt, int? ownerId)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO platform.dead_letter_discards
                (dead_letter_id, discarded_at, discarded_by, reason, owner_id, message_type)
            VALUES (@id, @discardedAt, @discardedBy, @reason, @ownerId, @messageType)
            """, connection);
        command.Parameters.AddWithValue("id", deadLetterId);
        command.Parameters.AddWithValue("discardedAt", discardedAt);
        command.Parameters.AddWithValue("discardedBy", TestTokens.CallerId);
        command.Parameters.AddWithValue("reason", Reason);
        command.Parameters.AddWithValue("ownerId", (object?)ownerId ?? DBNull.Value);
        command.Parameters.AddWithValue("messageType", "Throughline.Modules.Ordering.Contracts.Events.OrderConfirmedIntegrationEvent");
        await command.ExecuteNonQueryAsync();
    }

    private string ConnectionString =>
        _testFactory.Services.GetRequiredService<IConfiguration>().GetConnectionString("Throughline")
        ?? throw new InvalidOperationException("No Throughline connection string.");

    /// <param name="MessageOwnerId">The <c>ownerId</c> in the stored message JSON</param>
    private sealed record DiscardRow(
        string Reason,
        Guid DiscardedBy,
        int? OwnerId,
        int? MessageOwnerId,
        string? ReceivedAt);
}
