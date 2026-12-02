using Trackwise.Domain.Entities;
using Trackwise.Domain.Primitives.Enums;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.QuotationCommands.CreateQuotation;

/// <summary>
/// Shared "can this location be used on a quotation" rules, applied to lane stops and to
/// pickup/delivery doors alike, in both the create and update handlers.
/// </summary>
internal static class QuotationLocationRules
{
    /// <summary>Returns an error message, or null when the location is usable.</summary>
    public static string? ValidateUsable(Location loc, Guid customerId)
    {
        if (!loc.IsActive || loc.DeletedAt.HasValue)
            return $"Location '{loc.Id}' is invalid, inactive, or soft-deleted.";

        if (loc.MergedIntoId.HasValue)
            return $"Location '{loc.Code}' has been merged into another site and cannot be used.";

        if (loc.Type == LocationType.Zone)
            return $"Location '{loc.Code}' is a Zone grouping. Stops must reference physical facilities or delivery points.";

        if (loc.CustomerId.HasValue && loc.CustomerId.Value != customerId)
            return $"Private Location '{loc.Code}' does not belong to Customer '{customerId}'.";

        return null;
    }
}
