using Trackwise.Application.Abstractions;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Integrations.Monday.Commands;

/// <summary>
/// A Monday webhook call on <c>/webhooks/monday/{tenantId}/{secret}</c>. Monday signs nothing for
/// webhooks made with an account token, so the secret in the URL is the check, and the body is only
/// a hint: the row is always re-read from Monday before anything is saved.
/// </summary>
public class ProcessMondayWebhookCommand : ICommand<Result<MondayWebhookReply>>
{
    public required Guid TenantId { get; set; }
    public required string Secret { get; set; }
    public required string RawBody { get; set; }
}

/// <summary>Monday's handshake: a new webhook is only saved once its challenge is echoed back.</summary>
public sealed record MondayWebhookReply
{
    public string? Challenge { get; init; }
}
