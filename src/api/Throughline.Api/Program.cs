using Azure.Identity;
using JasperFx;
using JasperFx.Core;
using OpenTelemetry.Logs;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Throughline.Api;
using Throughline.Api.Auth;
using Throughline.Api.Cors;
using Throughline.Api.Database;
using Throughline.Api.Health;
using Throughline.Common.Events;
using Throughline.Common.Presentation.Http;
using Throughline.Modules.Inventory.Presentation;
using Throughline.Modules.MasterData.Presentation;
using Throughline.Modules.Ordering.Presentation;
using Throughline.Modules.Platform.Presentation;
using Throughline.Modules.Receiving.Presentation;
using Wolverine;
using Wolverine.AzureServiceBus;
using Wolverine.EntityFrameworkCore;
using Wolverine.ErrorHandling;
using Wolverine.Postgresql;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddThroughlineCors(builder.Configuration);
builder.Services.AddAuthentication().AddJwtBearer();
builder.Services.AddThroughlineAuthorization();

builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource =>
        resource.AddService(
            "throughline-api",
            serviceVersion: "1.0.0"))
    .WithTracing(tracing =>
    {
        tracing
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation()
            // Wolverine's spans, so logs written while handling a message carry the trace of the request that sent it
            .AddSource("Wolverine")
            .AddOtlpExporter();
    })
    .WithLogging(
        logging => logging.AddOtlpExporter(),
        options =>
        {
            // Ships the rendered message and scope attributes so Aspire's
            // Structured logs view isn't just empty templates.
            options.IncludeFormattedMessage = true;
            options.IncludeScopes = true;
        });


builder.Services.AddOpenApi();

var dbConnection = builder.Configuration.GetConnectionString("Throughline");

if (string.IsNullOrWhiteSpace(dbConnection))
{
    throw new InvalidOperationException(
        "Connection string 'Throughline' is missing or empty. " +
        "Set ConnectionStrings:Throughline in configuration.");
}

var dataSource = ThroughlineDataSource.Create(dbConnection, new DefaultAzureCredential());

// Built before the container because Wolverine's message store needs the instance now. Registered
// through a factory, not as an instance, so the container disposes it, and closes its pooled
// connections, when the app stops: it doesn't dispose instances it's given. Each module's DbContext
// takes it from the container.
builder.Services.AddSingleton(_ => dataSource);

builder.Services.AddThroughlineHealthChecks(dataSource);

var busConnection = builder.Configuration.GetConnectionString("Azure-Service-Bus");

if (string.IsNullOrWhiteSpace(busConnection))
{
    throw new InvalidOperationException(
        "Connection string 'Azure-Service-Bus' is missing or empty. " +
        "Set ConnectionStrings:Azure-Service-Bus in configuration.");
}

builder.Host.UseWolverine(opts =>
{
    opts.PersistMessagesWithPostgresql(dataSource, "wolverine");

    // Liquibase builds and changes the "wolverine" tables (db/changelog/wolverine), so Wolverine
    // never changes the schema itself. With storage out of date it only logs a warning.
    opts.AutoBuildMessageStorageOnStartup = AutoCreate.None;

    // EF Core transactional middleware: [Transactional] handlers commit their DbContext changes
    // and the incoming message's Handled status in one transaction.
    opts.UseEntityFrameworkCoreTransactions();
    opts.Policies.UseDurableLocalQueues();

    // Each handler of a message type gets its own subscription and copy of the message, so modules handling the
    // same integration event succeed, retry and dead-letter independently. 
    opts.MultipleHandlerBehavior = MultipleHandlerBehavior.Separated;

    // Poison messages (permanent/contract-violating failures) skip retries and go straight
    // to the dead-letter queue. Transient faults are left to throw normally so they retry.
    opts.OnException<UnrecoverableMessageException>().MoveToErrorQueue();

    // Schedules retries when an event handler throws an exception due to a message
    // containing lookup/reference data that doesn't exist in the module's local data store
    opts.OnException<MissingDependencyException>()
        .ScheduleRetry(1.Minutes(), 5.Minutes(), 15.Minutes())
        .Then.MoveToErrorQueue();

    // if service bus connection string is for the emulator, don't pass 
    // a credential; system queues are disabled bc wolverine won't have perms
    // for creating topics and subscriptions in QA and Prod
    if (busConnection.Contains("Endpoint="))
    {
        opts.UseAzureServiceBus(busConnection)
            .SystemQueuesAreEnabled(false);
    }
    else
    {
        opts.UseAzureServiceBus(busConnection, new DefaultAzureCredential())
            .SystemQueuesAreEnabled(false);
    }
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<RequestContext>();
builder.Services.AddScoped<IRequestContext, RequestContext>();

builder.Services.AddOrdering(builder.Configuration);
builder.Services.AddInventory(builder.Configuration);
builder.Services.AddReceiving(builder.Configuration);
builder.Services.AddPlatform(builder.Configuration);
builder.Services.AddMasterData(builder.Configuration);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.UseHttpsRedirection();
app.UseExceptionHandler();

// CORS runs before authentication so a 401 or 403 still carries the CORS headers the browser
// needs to show the web app the status.
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapOrdering();
app.MapInventory();
app.MapReceiving();
app.MapPlatform();
app.MapMasterData();
app.MapThroughlineHealthChecks();

app.Run();