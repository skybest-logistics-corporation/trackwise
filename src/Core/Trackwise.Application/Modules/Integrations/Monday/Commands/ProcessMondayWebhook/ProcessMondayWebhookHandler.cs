using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Trackwise.Application.Abstractions;
using Trackwise.Application.Abstractions.BackgroundJobs;
using Trackwise.Application.Abstractions.Integrations.Monday;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Integrations.Monday.Commands;

internal sealed class ProcessMondayWebhookHandler(
    IOptions<MondaySyncOptions> options,
    ICommandEnqueuer enqueuer,
    ILogger<ProcessMondayWebhookHandler> logger)
    : IAppRequestHandler<ProcessMondayWebhookCommand, Result<MondayWebhookReply>>
{
    public Task<Result<MondayWebhookReply>> Handle(ProcessMondayWebhookCommand req, CancellationToken ct)
    {
        var settings = options.Value;
        if (!SecretsMatch(req.Secret, settings.WebhookSecret))
        {
            return Task.FromResult(Reject("Monday webhook secret rejected"));
        }

        var boards = settings.ForTenant(req.TenantId);
        if (boards is null)
        {
            return Task.FromResult(Reject($"Monday webhook for tenant {req.TenantId}, which has no boards set up"));
        }

        JsonNode? body;
        try
        {
            body = JsonNode.Parse(req.RawBody);
        }
        catch (System.Text.Json.JsonException)
        {
            return Task.FromResult(Result<MondayWebhookReply>.Ok(new MondayWebhookReply()));
        }

        if (body?["challenge"]?.GetValue<string>() is { } challenge)
        {
            return Task.FromResult(Result<MondayWebhookReply>.Ok(new MondayWebhookReply { Challenge = challenge }));
        }

        var e = body?["event"];
        var boardId = ReadLong(e?["boardId"]);
        var itemId = ReadLong(e?["pulseId"]);
        var column = e?["columnId"]?.GetValue<string>();
        var kind = boardId is { } b ? boards.KindOf(b) : null;

        // Subitem boards, unknown boards and TrackWise's own write-backs need no re-read.
        if (kind is null || itemId is null || (column is not null && MondayBoardSchema.TrackWiseColumns.Contains(column)))
        {
            return Task.FromResult(Result<MondayWebhookReply>.Ok(new MondayWebhookReply()));
        }

        enqueuer.Enqueue(new SyncMondayItemCommand { TenantId = req.TenantId, Kind = kind.Value, ItemId = itemId.Value });
        return Task.FromResult(Result<MondayWebhookReply>.Ok(new MondayWebhookReply()));
    }

    private Result<MondayWebhookReply> Reject(string message)
    {
        logger.LogWarning("{Message}", message);
        return Result<MondayWebhookReply>.Fail(message, ErrorCodes.WebhookRejected);
    }

    private static long? ReadLong(JsonNode? node) =>
        node is not null && long.TryParse(node.ToString(), out var v) ? v : null;

    private static bool SecretsMatch(string provided, string expected)
    {
        if (string.IsNullOrEmpty(provided) || string.IsNullOrEmpty(expected))
        {
            return false;
        }

        var a = Encoding.UTF8.GetBytes(provided);
        var b = Encoding.UTF8.GetBytes(expected);
        return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
    }
}
