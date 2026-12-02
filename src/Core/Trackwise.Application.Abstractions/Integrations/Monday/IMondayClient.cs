namespace Trackwise.Application.Abstractions.Integrations.Monday;

/// <summary>
/// Monday.com's GraphQL API, with the one account token from <see cref="MondaySyncOptions.ApiToken" />.
/// </summary>
public interface IMondayClient
{
    /// <summary>Reads these items as they are now. Items Monday no longer has are left out.</summary>
    /// <exception cref="MondayApiException">Monday refused the request or could not be reached.</exception>
    Task<IReadOnlyList<MondayItemSnapshot>> GetItemsAsync(IReadOnlyCollection<long> itemIds, CancellationToken ct = default);

    /// <summary>Every item on a board, following Monday's page cursors.</summary>
    /// <exception cref="MondayApiException">Monday refused the request or could not be reached.</exception>
    Task<IReadOnlyList<MondayItemSnapshot>> GetBoardItemsAsync(long boardId, CancellationToken ct = default);

    /// <summary>The board's activity log after <paramref name="after" />, oldest first.</summary>
    /// <exception cref="MondayApiException">Monday refused the request or could not be reached.</exception>
    Task<IReadOnlyList<MondayActivity>> GetActivityAsync(long boardId, DateTime after, CancellationToken ct = default);

    /// <summary>
    /// Writes column values on one item. Keys are column ids; values are plain text for text and
    /// number columns, or a status label wrapped as <see cref="MondayStatusLabel" />.
    /// </summary>
    /// <exception cref="MondayApiException">Monday refused the request or could not be reached.</exception>
    Task ChangeColumnValuesAsync(long boardId, long itemId, IReadOnlyDictionary<string, object> values,
        CancellationToken ct = default);
}

/// <summary>A row as Monday holds it.</summary>
/// <param name="State">"active", "archived" or "deleted".</param>
public sealed record MondayItemSnapshot(
    long Id,
    long BoardId,
    string Name,
    string? GroupTitle,
    string State,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    int SubitemCount,
    IReadOnlyDictionary<string, MondayColumnValue> Columns)
{
    public string? Text(string columnId) =>
        Columns.TryGetValue(columnId, out var v) && !string.IsNullOrWhiteSpace(v.Text) ? v.Text.Trim() : null;

    public long? FirstLink(string columnId) =>
        Columns.TryGetValue(columnId, out var v) && v.LinkedItemIds.Count > 0 ? v.LinkedItemIds[0] : null;
}

/// <param name="Text">What Monday displays. A status cell with no value comes back null, never as its default label.</param>
public sealed record MondayColumnValue(string Type, string? Text, IReadOnlyList<long> LinkedItemIds);

/// <summary>One activity-log entry that touched an item.</summary>
/// <param name="Event">Monday's event name, e.g. "update_column_value", "create_pulse", "delete_pulse".</param>
/// <param name="ColumnId">For a column change, which column.</param>
/// <param name="Label">For a status change, the new label; null when it was cleared.</param>
/// <param name="PreviousLabel">For a status change, the label before.</param>
public sealed record MondayActivity(
    string Id,
    string Event,
    long ItemId,
    DateTime At,
    long? UserId,
    string? ColumnId,
    string? Label,
    string? PreviousLabel);

/// <summary>A status value to write: Monday takes the label text.</summary>
public sealed record MondayStatusLabel(string Label);

public sealed class MondayApiException(string message, Exception? inner = null) : Exception(message, inner);
