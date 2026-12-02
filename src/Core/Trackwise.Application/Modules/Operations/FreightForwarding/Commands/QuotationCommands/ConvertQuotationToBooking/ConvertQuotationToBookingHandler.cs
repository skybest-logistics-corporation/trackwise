using Microsoft.EntityFrameworkCore;
using Trackwise.Application.Abstractions;
using Trackwise.Application.Abstractions.CurrentUser;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Persistence;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Commands.QuotationCommands.ConvertQuotationToBooking;

internal sealed class ConvertQuotationToBookingHandler(ITenantUnitOfWork tenantUow, ICurrentUserService currentUserService)
    : IAppRequestHandler<ConvertQuotationToBookingCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ConvertQuotationToBookingCommand req, CancellationToken ct)
    {
        var currentUser = currentUserService.GetUserName();

        // Load everything Booking.CreateDraftFromQuotation reads: the issued price snapshots on each line,
        // plus TariffRate -> Tariff -> ContainerType (truck/container attributes) and ChargeCode (descriptions).
        // Without these, charges or tariff attributes silently come through empty.
        var quotation = await tenantUow.Repository<Quotation>().Query()
            .Include(q => q.Lines).ThenInclude(l => l.TariffRate).ThenInclude(r => r!.ChargeCode)
            .Include(q => q.Lines).ThenInclude(l => l.TariffRate).ThenInclude(r => r!.Tariff).ThenInclude(t => t!.ContainerType)
            .FirstOrDefaultAsync(q => q.Id == req.QuotationId, ct);

        if (quotation is null)
        {
            return Result<Guid>.Fail($"Quotation with ID '{req.QuotationId}' not found.");
        }

        if (quotation.Status != QuotationStatus.Accepted)
        {
            return Result<Guid>.Fail("Only Accepted quotations can be converted to a Booking.");
        }

        if (!req.Repeat)
        {
            var existingBooking = await tenantUow.Repository<Booking>().Query()
                .Where(b => b.QuotationId == req.QuotationId)
                .Select(b => (Guid?)b.Id)
                .FirstOrDefaultAsync(ct);

            if (existingBooking.HasValue)
                return Result<Guid>.Ok(existingBooking.Value);
        }

        var existingCount = await tenantUow.Repository<Booking>().Query()
            .IgnoreQueryFilters()
            .CountAsync(b => b.QuotationId == quotation.Id, ct);

        Booking booking;
        try
        {
            // Domain invariants (e.g. a line with no issued price snapshot) throw InvalidOperationException;
            // surface them as failed Results instead of 500s.
            booking = Booking.CreateDraftFromQuotation(
                quotation,
                bookingSequence: existingCount + 1,
                requestedPickupDate: req.RequestedPickupDate,
                requestedDeliveryDate: req.RequestedDeliveryDate,
                notes: req.Notes,
                createdBy: currentUser);

            quotation.RecordConvertedToBooking(booking.Id, booking.BookingNumber, currentUser);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return Result<Guid>.Fail(ex.Message);
        }

        await tenantUow.Repository<Booking>().AddAsync(booking, ct);
        await tenantUow.SaveChangesAsync(ct);

        return Result<Guid>.Ok(booking.Id);
    }
}
