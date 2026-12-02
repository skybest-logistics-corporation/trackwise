using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Trackwise.Application.Abstractions.Integrations.Monday;

namespace Trackwise.Infrastructure.Integrations.Monday;

internal sealed class MondayClient(HttpClient http, IOptions<MondaySyncOptions> options, ILogger<MondayClient> logger)
    : IMondayClient
{
    public const string Endpoint = "https://api.monday.com/v2";

    // 2025-10 is the first version that returns board_relation values as linked_item_ids.
    private const string ApiVersion = "2025-10";
    private const int ItemsPerCall = 100;
    private const int ActivityPageSize = 500;

    private const string ItemFields = """
        id name state created_at updated_at
        board { id } group { title } subitems { id }
        column_values { id type text value ... on BoardRelationValue { linked_item_ids } }
        """;

    public async Task<IReadOnlyList<MondayItemSnapshot>> GetItemsAsync(IReadOnlyCollection<long> itemIds,
        CancellationToken ct = default)
    {
        var result = new List<MondayItemSnapshot>();
        foreach (var chunk in itemIds.Distinct().Chunk(ItemsPerCall))
        {
            var data = await QueryAsync(
                $"query ($ids: [ID!]) {{ items(ids: $ids, limit: {ItemsPerCall}) {{ {ItemFields} }} }}",
                new { ids = chunk.Select(i => i.ToString()).ToArray() }, ct);
            result.AddRange(data["items"]!.AsArray().Select(n => ReadItem(n!)));
        }

        return result;
    }

    public async Task<IReadOnlyList<MondayItemSnapshot>> GetBoardItemsAsync(long boardId, CancellationToken ct = default)
    {
        var result = new List<MondayItemSnapshot>();
        string? cursor = null;
        do
        {
            var data = await QueryAsync(
                "query ($b: [ID!], $c: String) { boards(ids: $b) { items_page(limit: " + ItemsPerCall +
                ", cursor: $c) { cursor items { " + ItemFields + " } } } }",
                new { b = new[] { boardId.ToString() }, c = cursor }, ct);
            var page = data["boards"]![0]!["items_page"]!;
            result.AddRange(page["items"]!.AsArray().Select(n => ReadItem(n!)));
            cursor = page["cursor"]?.GetValue<string>();
        } while (cursor is not null);

        return result;
    }

    public async Task<IReadOnlyList<MondayActivity>> GetActivityAsync(long boardId, DateTime after,
        CancellationToken ct = default)
    {
        var result = new List<MondayActivity>();
        for (var page = 1; ; page++)
        {
            var data = await QueryAsync(
                "query ($b: [ID!], $f: ISO8601DateTime, $p: Int) { boards(ids: $b) { activity_logs(from: $f, limit: " +
                ActivityPageSize + ", page: $p) { id event data created_at user_id } } }",
                new { b = new[] { boardId.ToString() }, f = after.ToString("yyyy-MM-ddTHH:mm:ssZ"), p = page }, ct);
            var logs = data["boards"]![0]!["activity_logs"]!.AsArray();
            foreach (var log in logs)
            {
                if (ReadActivity(log!) is { } activity && activity.At > after)
                {
                    result.Add(activity);
                }
            }

            if (logs.Count < ActivityPageSize)
            {
                break;
            }
        }

        return result.OrderBy(a => a.At).ToList();
    }

    public async Task ChangeColumnValuesAsync(long boardId, long itemId, IReadOnlyDictionary<string, object> values,
        CancellationToken ct = default)
    {
        var json = new JsonObject();
        foreach (var (column, value) in values)
        {
            json[column] = value switch
            {
                MondayStatusLabel s => new JsonObject { ["label"] = s.Label },
                _ => JsonValue.Create(value.ToString() ?? string.Empty)
            };
        }

        await QueryAsync(
            "mutation ($b: ID!, $i: ID!, $v: JSON!) { change_multiple_column_values(board_id: $b, item_id: $i, " +
            "column_values: $v, create_labels_if_missing: false) { id } }",
            new { b = boardId.ToString(), i = itemId.ToString(), v = json.ToJsonString() }, ct);
    }

    private async Task<JsonNode> QueryAsync(string query, object variables, CancellationToken ct)
    {
        var token = options.Value.ApiToken;
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new MondayApiException("MondaySync:ApiToken is not set.");
        }

        for (var attempt = 1; ; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
            {
                Content = JsonContent.Create(new { query, variables })
            };
            request.Headers.TryAddWithoutValidation("Authorization", token);
            request.Headers.Add("API-Version", ApiVersion);

            string body;
            HttpStatusCode status;
            try
            {
                using var response = await http.SendAsync(request, ct);
                status = response.StatusCode;
                body = await response.Content.ReadAsStringAsync(ct);
            }
            catch (HttpRequestException ex)
            {
                throw new MondayApiException($"Monday could not be reached: {ex.Message}", ex);
            }

            var retryable = status is HttpStatusCode.TooManyRequests || (int)status >= 500 ||
                            body.Contains("ComplexityException", StringComparison.Ordinal) ||
                            body.Contains("RATE_LIMIT", StringComparison.Ordinal);
            if (retryable && attempt < 3)
            {
                logger.LogWarning("Monday API busy (HTTP {Status}); retrying in {Seconds}s", (int)status, attempt * 10);
                await Task.Delay(TimeSpan.FromSeconds(attempt * 10), ct);
                continue;
            }

            JsonNode? root;
            try
            {
                root = JsonNode.Parse(body);
            }
            catch (JsonException)
            {
                throw new MondayApiException($"Monday returned HTTP {(int)status} with a body that isn't JSON.");
            }

            var errors = root?["errors"] ?? root?["error_message"];
            if (errors is not null || root?["data"] is null)
            {
                throw new MondayApiException($"Monday refused the request: {Truncate(errors?.ToJsonString() ?? body)}");
            }

            return root["data"]!;
        }
    }

    private static MondayItemSnapshot ReadItem(JsonNode n)
    {
        var columns = new Dictionary<string, MondayColumnValue>();
        foreach (var c in n["column_values"]!.AsArray())
        {
            var type = c!["type"]?.GetValue<string>() ?? "";
            var text = c["text"]?.GetValue<string>();

            // A blank status cell reads back as its default label in `text`; only `value` tells blank apart.
            if (type == "status" && c["value"] is null)
            {
                text = null;
            }

            var links = c["linked_item_ids"]?.AsArray()
                .Select(x => long.Parse(x!.GetValue<string>()))
                .ToList() ?? [];
            columns[c["id"]!.GetValue<string>()] = new MondayColumnValue(type, text, links);
        }

        return new MondayItemSnapshot(
            long.Parse(n["id"]!.GetValue<string>()),
            long.Parse(n["board"]!["id"]!.GetValue<string>()),
            n["name"]!.GetValue<string>(),
            n["group"]?["title"]?.GetValue<string>(),
            n["state"]?.GetValue<string>() ?? "active",
            ReadDate(n["created_at"]) ?? DateTime.UtcNow,
            ReadDate(n["updated_at"]),
            n["subitems"]?.AsArray().Count ?? 0,
            columns);
    }

    private static DateTime? ReadDate(JsonNode? node) =>
        node?.GetValue<string>() is { } s && DateTime.TryParse(s, null,
            System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal,
            out var d)
            ? d
            : null;

    /// <summary>
    /// Activity entries carry their payload as a JSON string. Only entries about an item are kept.
    /// <c>created_at</c> is 100-nanosecond units since the Unix epoch, i.e. .NET ticks from 1970.
    /// </summary>
    private static MondayActivity? ReadActivity(JsonNode log)
    {
        var data = JsonNode.Parse(log["data"]?.GetValue<string>() ?? "{}");
        var pulseId = data?["pulse_id"];
        if (pulseId is null || !long.TryParse(log["created_at"]?.GetValue<string>(), out var ticks))
        {
            return null;
        }

        long? userId = long.TryParse(log["user_id"]?.ToString(), out var u) ? u : null;
        var columnType = data!["column_type"]?.GetValue<string>();
        var isStatus = columnType is "color" or "status";

        return new MondayActivity(
            log["id"]!.GetValue<string>(),
            log["event"]!.GetValue<string>(),
            long.Parse(pulseId.ToString()),
            DateTime.UnixEpoch.AddTicks(ticks),
            userId,
            data["column_id"]?.GetValue<string>(),
            isStatus ? data["value"]?["label"]?["text"]?.GetValue<string>() : null,
            isStatus ? data["previous_value"]?["label"]?["text"]?.GetValue<string>() : null);
    }

    private static string Truncate(string s) => s.Length <= 400 ? s : s[..400];
}
