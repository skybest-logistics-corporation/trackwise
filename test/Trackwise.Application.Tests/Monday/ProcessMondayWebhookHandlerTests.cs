using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Trackwise.Application.Abstractions.BackgroundJobs;
using Trackwise.Application.Abstractions.Integrations.Monday;
using Trackwise.Application.Modules.Integrations.Monday.Commands;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Shared.Models;
using Xunit;

namespace Trackwise.Application.Tests.Monday;

public class ProcessMondayWebhookHandlerTests
{
    private const string Secret = "s3cret-path-segment";
    private static readonly Guid TenantId = Guid.NewGuid();

    private readonly ICommandEnqueuer enqueuer = Substitute.For<ICommandEnqueuer>();
    private readonly ProcessMondayWebhookHandler sut;

    public ProcessMondayWebhookHandlerTests()
    {
        var options = Options.Create(new MondaySyncOptions
        {
            ApiToken = "token",
            WebhookSecret = Secret,
            Tenants = [new MondayTenantBoards { TenantId = TenantId, Bookings = 500, Quotations = 300 }]
        });
        sut = new ProcessMondayWebhookHandler(options, enqueuer, NullLogger<ProcessMondayWebhookHandler>.Instance);
    }

    [Fact]
    public async Task Wrong_secret_is_rejected()
    {
        var result = await Send("""{"challenge":"abc"}""", secret: "guess");

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.WebhookRejected, result.ErrorCode);
    }

    [Fact]
    public async Task Unknown_tenant_is_rejected()
    {
        var result = await Send("""{"challenge":"abc"}""", tenant: Guid.NewGuid());

        Assert.False(result.IsSuccess);
    }

    [Fact]
    public async Task Handshake_echoes_the_challenge()
    {
        var result = await Send("""{"challenge":"abc123"}""");

        Assert.Equal("abc123", result.Value!.Challenge);
    }

    [Fact]
    public async Task Status_change_enqueues_a_reread_of_that_row()
    {
        await Send("""{"event":{"type":"update_column_value","boardId":500,"pulseId":42,"columnId":"b_status"}}""");

        enqueuer.Received(1).Enqueue(Arg.Is<SyncMondayItemCommand>(c =>
            c.TenantId == TenantId && c.Kind == MondayBoardKind.Booking && c.ItemId == 42));
    }

    [Theory]
    [InlineData("""{"event":{"boardId":500,"pulseId":42,"columnId":"tw_ref"}}""")]
    [InlineData("""{"event":{"boardId":999,"pulseId":42,"columnId":"b_status"}}""")]
    [InlineData("not json")]
    public async Task Own_write_backs_unknown_boards_and_junk_are_acknowledged_without_a_reread(string body)
    {
        var result = await Send(body);

        Assert.True(result.IsSuccess);
        enqueuer.DidNotReceiveWithAnyArgs().Enqueue(Arg.Any<SyncMondayItemCommand>());
    }

    private Task<Result<MondayWebhookReply>> Send(string body, string secret = Secret, Guid? tenant = null) =>
        sut.Handle(new ProcessMondayWebhookCommand
        {
            TenantId = tenant ?? TenantId, Secret = secret, RawBody = body
        }, CancellationToken.None);
}
