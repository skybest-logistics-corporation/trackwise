using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Trackwise.Application.Abstractions.Integrations.Monday;

namespace Trackwise.Infrastructure.Integrations.Monday;

/// <summary>Sends one GraphQL request to Monday and reads the shared parts of its answers.</summary>
internal static class MondayTransport
{
    public const string Endpoint = "https://api.monday.com/v2";

    // 2025-10 is the first version that returns board_relation values as linked_item_ids.
    private const string ApiVersion = "2025-10";

    public static async Task<JsonNode> QueryAsync(HttpClient http, string token, ILogger logger, string query,
        object variables, CancellationToken ct)
    {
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

    /// <summary>A row's or subitem's <c>column_values</c>, keyed by column id.</summary>
    public static Dictionary<string, MondayColumnValue> ReadColumns(JsonNode? columnValues)
    {
        var columns = new Dictionary<string, MondayColumnValue>();
        foreach (var c in columnValues?.AsArray() ?? [])
        {
            var type = c!["type"]?.GetValue<string>() ?? "";
            var text = c["text"]?.GetValue<string>();

            // A blank status cell reads back as its default label in `text`; only `value` tells blank apart.
            if (type == "status" && c["value"] is null)
            {
                text = null;
            }

            var links = c["linked_item_ids"]?.AsArray()
                .Select(x => long.Parse(x!.GetValue<string>(), CultureInfo.InvariantCulture))
                .ToList() ?? [];
            columns[c["id"]!.GetValue<string>()] = new MondayColumnValue(type, text, links);
        }

        return columns;
    }

    public static DateTime? ReadDate(JsonNode? node) =>
        node?.GetValue<string>() is { } s && DateTime.TryParse(s, CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var d)
            ? d
            : null;

    public static long ReadId(JsonNode? node) => long.Parse(node!.GetValue<string>(), CultureInfo.InvariantCulture);

    private static string Truncate(string s) => s.Length <= 400 ? s : s[..400];
}
