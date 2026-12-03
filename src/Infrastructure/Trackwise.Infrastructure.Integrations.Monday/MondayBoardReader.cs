using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Trackwise.Application.Abstractions.Integrations.Monday;

namespace Trackwise.Infrastructure.Integrations.Monday;

/// <summary>
/// Reads whole boards for reports. Every request goes through <see cref="ReadAsync" />, which
/// refuses anything but a query, so this class cannot change a board even by mistake.
/// </summary>
internal sealed class MondayBoardReader(
    HttpClient http,
    IOptions<MondaySyncOptions> options,
    ILogger<MondayBoardReader> logger) : IMondayBoardReader
{
    private const int RowsPerCall = 100;

    private const string RowFields = """
        id name state created_at updated_at group { title }
        column_values { id type text value ... on BoardRelationValue { linked_item_ids } }
        subitems { id name updated_at column_values { id type text value ... on BoardRelationValue { linked_item_ids } } }
        """;

    public async Task<MondayBoardRead> ReadBoardAsync(long boardId, CancellationToken ct = default)
    {
        var board = (await ReadAsync(
            "query ($b: [ID!]) { boards(ids: $b) { id name updated_at } }",
            new { b = new[] { boardId.ToString() } }, ct))["boards"]![0]
            ?? throw new MondayApiException($"Board {boardId} was not found or the token can't see it.");

        var rows = new List<MondayRow>();
        string? cursor = null;
        do
        {
            var page = (await ReadAsync(
                "query ($b: [ID!], $c: String) { boards(ids: $b) { items_page(limit: " + RowsPerCall +
                ", cursor: $c) { cursor items { " + RowFields + " } } } }",
                new { b = new[] { boardId.ToString() }, c = cursor }, ct))["boards"]![0]!["items_page"]!;
            rows.AddRange(page["items"]!.AsArray()
                .Where(n => (n!["state"]?.GetValue<string>() ?? "active") == "active")
                .Select(n => ReadRow(n!)));
            cursor = page["cursor"]?.GetValue<string>();
        } while (cursor is not null);

        return new MondayBoardRead(boardId, board["name"]!.GetValue<string>(),
            MondayTransport.ReadDate(board["updated_at"]), rows);
    }

    /// <summary>The only way out to Monday from this class: queries only, never a mutation.</summary>
    internal Task<JsonNode> ReadAsync(string query, object variables, CancellationToken ct)
    {
        if (!query.TrimStart().StartsWith("query", StringComparison.OrdinalIgnoreCase) ||
            query.Contains("mutation", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The Monday board reader only reads; it never sends a mutation.");
        }

        return MondayTransport.QueryAsync(http, options.Value.ApiToken, logger, query, variables, ct);
    }

    private static MondayRow ReadRow(JsonNode n) => new(
        MondayTransport.ReadId(n["id"]),
        n["name"]!.GetValue<string>(),
        n["group"]?["title"]?.GetValue<string>(),
        MondayTransport.ReadDate(n["created_at"]) ?? DateTime.UtcNow,
        MondayTransport.ReadDate(n["updated_at"]),
        MondayTransport.ReadColumns(n["column_values"]),
        (n["subitems"]?.AsArray() ?? []).Select(s => new MondaySubitem(
            MondayTransport.ReadId(s!["id"]),
            s["name"]!.GetValue<string>(),
            MondayTransport.ReadDate(s["updated_at"]),
            MondayTransport.ReadColumns(s["column_values"]))).ToList());
}
