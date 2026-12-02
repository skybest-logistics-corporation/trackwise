using Trackwise.Domain.Primitives.Enums;

namespace Trackwise.Shared.Models;

public record QuotationStatusCountDto
{
    public QuotationStatus Status { get; init; }
    public int Count { get; init; }
}
