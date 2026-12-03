namespace Trackwise.Application.Modules.Platform.Reports.Queries;

/// <param name="Index">0 when no stage subitem is filled in, else 1 (Telemarketing) to 6 (Booking).</param>
internal sealed record DealProgress(int Index, string? Status, DateOnly? Date, string? Remark)
{
    public string Stage => CclDealStages.NameOf(Index);

    public bool OnHold => Status?.Contains("HOLD", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>A deal is won once it reaches Booking, or once its Closed Deal step is Done.</summary>
    public bool Won => Index == CclDealStages.Order.Count ||
                       (Index == CclDealStages.Order.Count - 1 && string.Equals(Status, "Done", StringComparison.OrdinalIgnoreCase));
}
