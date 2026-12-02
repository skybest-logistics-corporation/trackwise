namespace Trackwise.Domain.Primitives.Enums;

/// <summary>
/// Which of the CCL Sales &amp; Booking boards on Monday a synced row came from. The order is the
/// sync order: a booking is priced from its tariff line, so tariffs are read before bookings.
/// </summary>
public enum MondayBoardKind
{
    Account,
    Inquiry,
    Quotation,
    Tariff,
    Booking
}
