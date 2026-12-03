namespace Trackwise.Application.Abstractions.Integrations.Monday;

/// <summary>
/// Reads whole Monday boards, subitems included. Read-only by construction: it has no write
/// method, and its transport refuses any GraphQL mutation. Used for boards staff work on that
/// TrackWise must never change (the CCL MARKETING boards).
/// </summary>
public interface IMondayBoardReader
{
    /// <summary>The board with every active row and each row's subitems.</summary>
    /// <exception cref="MondayApiException">Monday refused the request or could not be reached.</exception>
    Task<MondayBoardRead> ReadBoardAsync(long boardId, CancellationToken ct = default);
}

/// <param name="UpdatedAt">When anything on the board last changed, as Monday reports it.</param>
public sealed record MondayBoardRead(long Id, string Name, DateTime? UpdatedAt, IReadOnlyList<MondayRow> Rows);

/// <summary>A board row with its subitems.</summary>
public sealed record MondayRow(
    long Id,
    string Name,
    string? GroupTitle,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    IReadOnlyDictionary<string, MondayColumnValue> Columns,
    IReadOnlyList<MondaySubitem> Subitems)
{
    public string? Text(string columnId) =>
        Columns.TryGetValue(columnId, out var v) && !string.IsNullOrWhiteSpace(v.Text) ? v.Text.Trim() : null;
}

public sealed record MondaySubitem(
    long Id,
    string Name,
    DateTime? UpdatedAt,
    IReadOnlyDictionary<string, MondayColumnValue> Columns);
