using Microsoft.EntityFrameworkCore;
using Trackwise.Application.Abstractions;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Entities.FreightForwarding;
using Trackwise.Domain.Persistence;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Domain.Primitives.Enums.QuotationEvents;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Platform.Reports.Queries;

internal sealed class RateOffersReportHandler(ITenantUnitOfWork tenantUow)
    : IAppRequestHandler<RateOffersReportQuery, Result<RateOffersReportDto>>
{
    private sealed record PricedQuotation(
        Quotation Entity,
        decimal CostingAmount,
        decimal OfferedAmount,
        decimal DifferenceAmount,
        double MarginPercent);

    private sealed record InquiryGroup(
        Guid GroupId,
        PricedQuotation Latest,
        IReadOnlyList<PricedQuotation> Revisions,
        int ProposalRounds,
        bool WasSentToClient,
        bool IsAccepted,
        bool IsClientDeclined,
        bool IsInternalRejected,
        bool IsExpired,
        bool IsConvertedToBooking,
        double? DaysToDecision);

    public async Task<Result<RateOffersReportDto>> Handle(RateOffersReportQuery req, CancellationToken ct)
    {
        var queryable = tenantUow.Repository<Quotation>().Query().AsNoTracking();

        if (req.StartDate != default)
        {
            var from = DateTime.SpecifyKind(req.StartDate, DateTimeKind.Utc);
            queryable = queryable.Where(q => q.CreatedAt >= from);
        }

        if (req.EndDate != default)
        {
            var to = DateTime.SpecifyKind(req.EndDate, DateTimeKind.Utc);
            queryable = queryable.Where(q => q.CreatedAt <= to);
        }

        var quotations = await queryable
            .Include(q => q.Lines).ThenInclude(l => l.TariffRate!).ThenInclude(r => r!.ChargeCode)
            .Include(q => q.Lines).ThenInclude(l => l.TariffRate!).ThenInclude(r => r!.Tariff)
            .OrderByDescending(q => q.CreatedAt)
            .ToListAsync(ct);

        var customerIds = quotations.Select(q => q.CustomerId).Distinct().ToList();
        var customerNames = customerIds.Count > 0
            ? await tenantUow.Repository<Customer>().Query()
                .Where(c => customerIds.Contains(c.Id))
                .Select(c => new { c.Id, c.Name })
                .ToDictionaryAsync(c => c.Id, c => c.Name, ct)
            : [];

        var quotationIds = quotations.Select(q => q.Id).ToList();
        var bookedQuotationIds = quotationIds.Count > 0
            ? (await tenantUow.Repository<Booking>().Query()
                .Where(b => b.QuotationId.HasValue && quotationIds.Contains(b.QuotationId.Value))
                .Select(b => b.QuotationId!.Value)
                .Distinct()
                .ToListAsync(ct))
                .ToHashSet()
            : [];

        // Expiring stores who did it only on the timeline, so read the actor from there.
        var expiredIds = quotations.Where(q => q.Status == QuotationStatus.Expired).Select(q => q.Id).ToList();
        var expiryEvents = expiredIds.Count > 0
            ? (await tenantUow.Repository<QuotationEvent>().Query()
                .AsNoTracking()
                .Where(e => expiredIds.Contains(e.QuotationId) && e.Type == QuotationEventType.Expired)
                .Select(e => new { e.QuotationId, e.Actor, e.OccurredAt })
                .ToListAsync(ct))
                .GroupBy(e => e.QuotationId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(e => e.OccurredAt).Select(e => (e.Actor, e.OccurredAt)).First())
            : [];

        var pricedQuotations = quotations.Select(PriceQuotation).ToList();
        var inquiries = BuildInquiryGroups(pricedQuotations, bookedQuotationIds);

        var totalInquiries = inquiries.Count;
        var totalProposalVersions = pricedQuotations.Count;
        var sentToClientCount = inquiries.Count(i => i.WasSentToClient);
        var acceptedCount = inquiries.Count(i => i.IsAccepted);
        var convertedToBookingCount = inquiries.Count(i => i.IsConvertedToBooking);
        var clientDeclinedCount = inquiries.Count(i => i.IsClientDeclined);
        var internalRejectedCount = inquiries.Count(i => i.IsInternalRejected);
        var expiredCount = inquiries.Count(i => i.IsExpired);

        var decidedByClientCount = acceptedCount + clientDeclinedCount + expiredCount;
        var salesConversionRate = decidedByClientCount > 0
            ? (double)acceptedCount / decidedByClientCount * 100.0
            : 0.0;
        var lostOpportunityRate = decidedByClientCount > 0
            ? (double)(clientDeclinedCount + expiredCount) / decidedByClientCount * 100.0
            : 0.0;
        var bookingConversionRate = acceptedCount > 0
            ? (double)convertedToBookingCount / acceptedCount * 100.0
            : 0.0;

        var avgProposalRounds = totalInquiries > 0
            ? inquiries.Average(i => (double)i.ProposalRounds)
            : 0.0;

        var decisionDurations = inquiries
            .Where(i => i.DaysToDecision.HasValue)
            .Select(i => i.DaysToDecision!.Value)
            .ToList();
        var avgDaysToDecision = decisionDurations.Count > 0
            ? decisionDurations.Average()
            : 0.0;

        var acceptedInquiries = inquiries.Where(i => i.IsAccepted).ToList();
        var lostInquiries = inquiries.Where(i => i.IsClientDeclined || i.IsExpired).ToList();

        var totalAcceptedOffered = acceptedInquiries.Sum(i => i.Latest.OfferedAmount);
        var totalAcceptedCosting = acceptedInquiries.Sum(i => i.Latest.CostingAmount);
        var totalAcceptedMargin = totalAcceptedOffered - totalAcceptedCosting;
        var avgAcceptedMarginPercent = totalAcceptedOffered > 0
            ? (double)(totalAcceptedMargin / totalAcceptedOffered * 100m)
            : 0.0;

        var totalLostOffered = lostInquiries.Sum(i => i.Latest.OfferedAmount);
        var totalLostCosting = lostInquiries.Sum(i => i.Latest.CostingAmount);
        var avgLostMarginPercent = totalLostOffered > 0
            ? (double)((totalLostOffered - totalLostCosting) / totalLostOffered * 100m)
            : 0.0;

        var dto = new RateOffersReportDto
        {
            TotalInquiries = totalInquiries,
            TotalProposalVersions = totalProposalVersions,
            SentToClientCount = sentToClientCount,
            AcceptedCount = acceptedCount,
            ConvertedToBookingCount = convertedToBookingCount,
            ClientDeclinedCount = clientDeclinedCount,
            InternalRejectedCount = internalRejectedCount,
            ExpiredCount = expiredCount,
            SalesConversionRate = salesConversionRate,
            LostOpportunityRate = lostOpportunityRate,
            BookingConversionRate = bookingConversionRate,
            AverageProposalRounds = avgProposalRounds,
            AverageDaysToDecision = avgDaysToDecision,
            TotalAcceptedOfferedAmount = totalAcceptedOffered,
            TotalAcceptedCostingAmount = totalAcceptedCosting,
            TotalAcceptedMarginAmount = totalAcceptedMargin,
            AverageAcceptedMarginPercent = avgAcceptedMarginPercent,
            TotalLostOfferedAmount = totalLostOffered,
            AverageLostMarginPercent = avgLostMarginPercent,
            PipelineBreakdown = BuildPipelineBreakdown(inquiries, totalInquiries),
            ProposalRoundsBreakdown = BuildProposalRoundsBreakdown(inquiries),
            FreightModeBreakdown = BuildFreightModeBreakdown(inquiries),
            CostingMarginComparison = BuildCostingMarginComparison(inquiries),
            ClientConversions = BuildClientConversions(inquiries, customerNames),
            LostOpportunities = BuildLostOpportunitiesLog(pricedQuotations, customerNames, expiryEvents)
        };

        return Result<RateOffersReportDto>.Ok(dto);
    }

    private static PricedQuotation PriceQuotation(Quotation q)
    {
        decimal costing = 0m;
        decimal offered = 0m;

        foreach (var line in q.Lines)
        {
            try
            {
                var (buying, selling) = q.PriceLine(line);
                costing += buying.Amount;
                offered += selling.Amount;
            }
            catch (InvalidOperationException)
            {
                var (buying, selling) = line.Price();
                costing += buying.Amount;
                offered += selling.Amount;
            }
        }

        var diff = offered - costing;
        var marginPct = offered > 0 ? (double)(diff / offered * 100m) : 0.0;

        return new PricedQuotation(q, costing, offered, diff, marginPct);
    }

    private static List<InquiryGroup> BuildInquiryGroups(
        List<PricedQuotation> pricedQuotations,
        HashSet<Guid> bookedQuotationIds)
    {
        return pricedQuotations
            .GroupBy(p => p.Entity.RevisionGroupId == Guid.Empty ? p.Entity.Id : p.Entity.RevisionGroupId)
            .Select(group =>
            {
                var revisions = group.OrderBy(p => p.Entity.RevisionNumber).ToList();
                var latest = revisions[^1];
                var q = latest.Entity;

                var wasSent = revisions.Any(r =>
                    r.Entity.IssuedAt.HasValue ||
                    r.Entity.Status is QuotationStatus.Issued or QuotationStatus.Accepted or QuotationStatus.Expired);

                var isAccepted = q.Status == QuotationStatus.Accepted;
                var isExpired = q.Status == QuotationStatus.Expired;
                var isRejected = q.Status is QuotationStatus.Rejected or QuotationStatus.AutoDeclined;
                var isClientDeclined = isRejected && (q.IssuedAt.HasValue || wasSent);
                var isInternalRejected = isRejected && !isClientDeclined;
                var isBooked = revisions.Any(r => bookedQuotationIds.Contains(r.Entity.Id));

                var firstIssuedAt = revisions
                    .Where(r => r.Entity.IssuedAt.HasValue)
                    .Select(r => r.Entity.IssuedAt!.Value)
                    .FirstOrDefault();

                DateTimeOffset? decisionAt = isAccepted
                    ? q.AcceptedAt
                    : isClientDeclined
                        ? q.RejectedAt
                        : null;

                double? daysToDecision = firstIssuedAt != default && decisionAt.HasValue && decisionAt.Value >= firstIssuedAt
                    ? (decisionAt.Value - firstIssuedAt).TotalDays
                    : null;

                return new InquiryGroup(
                    group.Key,
                    latest,
                    revisions,
                    revisions.Max(r => Math.Max(1, r.Entity.RevisionNumber)),
                    wasSent,
                    isAccepted,
                    isClientDeclined,
                    isInternalRejected,
                    isExpired,
                    isBooked,
                    daysToDecision);
            })
            .ToList();
    }

    private static List<RateOfferPipelineStageDto> BuildPipelineBreakdown(
        List<InquiryGroup> inquiries,
        int totalInquiries)
    {
        var stages = new (string Label, Func<InquiryGroup, bool> Predicate)[]
        {
            ("Draft / Preparation of Costing", i => i.Latest.Entity.Status == QuotationStatus.Draft),
            ("Manager's Approval", i => i.Latest.Entity.Status == QuotationStatus.PendingApproval),
            ("Approved (For Sending)", i => i.Latest.Entity.Status == QuotationStatus.Approved),
            ("Sent to Client (Awaiting Confirmation)", i => i.Latest.Entity.Status == QuotationStatus.Issued),
            ("Accepted (Approved by Client)", i => i.IsAccepted),
            ("Converted to Booking", i => i.IsConvertedToBooking),
            ("Lost Opportunity (Client Declined)", i => i.IsClientDeclined),
            ("Expired Offer", i => i.IsExpired),
            ("Internal Costing Rejected", i => i.IsInternalRejected)
        };

        var denominator = Math.Max(1, totalInquiries);

        return stages
            .Select(stage =>
            {
                var matches = inquiries.Where(stage.Predicate).ToList();
                var costing = matches.Sum(m => m.Latest.CostingAmount);
                var offered = matches.Sum(m => m.Latest.OfferedAmount);
                return new RateOfferPipelineStageDto
                {
                    Stage = stage.Label,
                    Count = matches.Count,
                    TotalCostingAmount = costing,
                    TotalOfferedAmount = offered,
                    TotalMarginAmount = offered - costing,
                    Percentage = (double)matches.Count / denominator * 100.0
                };
            })
            .ToList();
    }

    private static List<ProposalRoundBreakdownDto> BuildProposalRoundsBreakdown(List<InquiryGroup> inquiries)
    {
        var buckets = new (string Label, Func<InquiryGroup, bool> Predicate)[]
        {
            ("1st Proposal", i => i.ProposalRounds == 1),
            ("2nd Proposal", i => i.ProposalRounds == 2),
            ("3rd+ Proposal (Negotiated)", i => i.ProposalRounds >= 3)
        };

        return buckets
            .Select(bucket =>
            {
                var matches = inquiries.Where(bucket.Predicate).ToList();
                var accepted = matches.Count(m => m.IsAccepted);
                var lost = matches.Count(m => m.IsClientDeclined);
                var expired = matches.Count(m => m.IsExpired);
                var decided = accepted + lost + expired;
                var durations = matches
                    .Where(m => m.DaysToDecision.HasValue)
                    .Select(m => m.DaysToDecision!.Value)
                    .ToList();

                return new ProposalRoundBreakdownDto
                {
                    ProposalRound = bucket.Label,
                    InquiryCount = matches.Count,
                    AcceptedCount = accepted,
                    LostOpportunityCount = lost,
                    ExpiredCount = expired,
                    ConversionRate = decided > 0 ? (double)accepted / decided * 100.0 : 0.0,
                    AverageDaysToDecision = durations.Count > 0 ? durations.Average() : 0.0,
                    TotalOfferedAmount = matches.Sum(m => m.Latest.OfferedAmount)
                };
            })
            .ToList();
    }

    private static List<FreightModeConversionDto> BuildFreightModeBreakdown(List<InquiryGroup> inquiries)
    {
        return inquiries
            .GroupBy(i => i.Latest.Entity.FreightMode)
            .OrderByDescending(g => g.Count())
            .Select(g =>
            {
                var items = g.ToList();
                var accepted = items.Count(i => i.IsAccepted);
                var lost = items.Count(i => i.IsClientDeclined);
                var expired = items.Count(i => i.IsExpired);
                var decided = accepted + lost + expired;
                var costing = items.Sum(i => i.Latest.CostingAmount);
                var offered = items.Sum(i => i.Latest.OfferedAmount);

                return new FreightModeConversionDto
                {
                    FreightMode = g.Key.ToString(),
                    InquiryCount = items.Count,
                    SentToClientCount = items.Count(i => i.WasSentToClient),
                    AcceptedCount = accepted,
                    LostOpportunityCount = lost + expired,
                    ConversionRate = decided > 0 ? (double)accepted / decided * 100.0 : 0.0,
                    TotalCostingAmount = costing,
                    TotalOfferedAmount = offered,
                    AverageMarginPercent = offered > 0 ? (double)((offered - costing) / offered * 100m) : 0.0
                };
            })
            .ToList();
    }

    private static List<CostingMarginSummaryDto> BuildCostingMarginComparison(List<InquiryGroup> inquiries)
    {
        var groups = new (string Label, Func<InquiryGroup, bool> Predicate)[]
        {
            ("Accepted Rate Offers (Won)", i => i.IsAccepted),
            ("Lost Opportunities (Client Declined)", i => i.IsClientDeclined),
            ("Expired Rate Offers", i => i.IsExpired),
            ("All Proposals Sent to Client", i => i.WasSentToClient)
        };

        return groups
            .Select(g =>
            {
                var matches = inquiries.Where(g.Predicate).ToList();
                var costing = matches.Sum(m => m.Latest.CostingAmount);
                var offered = matches.Sum(m => m.Latest.OfferedAmount);
                var diff = offered - costing;

                return new CostingMarginSummaryDto
                {
                    OutcomeGroup = g.Label,
                    OfferCount = matches.Count,
                    TotalCostingAmount = costing,
                    TotalOfferedAmount = offered,
                    TotalDifferenceAmount = diff,
                    MarginPercentage = offered > 0 ? (double)(diff / offered * 100m) : 0.0
                };
            })
            .ToList();
    }

    private static List<ClientRateOfferConversionDto> BuildClientConversions(
        List<InquiryGroup> inquiries,
        Dictionary<Guid, string> customerNames)
    {
        return inquiries
            .GroupBy(i => i.Latest.Entity.CustomerId)
            .Select(g =>
            {
                var items = g.ToList();
                var acceptedItems = items.Where(i => i.IsAccepted).ToList();
                var accepted = acceptedItems.Count;
                var lost = items.Count(i => i.IsClientDeclined);
                var expired = items.Count(i => i.IsExpired);
                var decided = accepted + lost + expired;

                var acceptedOffered = acceptedItems.Sum(i => i.Latest.OfferedAmount);
                var acceptedCosting = acceptedItems.Sum(i => i.Latest.CostingAmount);

                return new ClientRateOfferConversionDto
                {
                    CustomerId = g.Key,
                    CustomerName = customerNames.GetValueOrDefault(g.Key, "Unknown Client"),
                    InquiryCount = items.Count,
                    SentToClientCount = items.Count(i => i.WasSentToClient),
                    AcceptedCount = accepted,
                    ConvertedToBookingCount = items.Count(i => i.IsConvertedToBooking),
                    LostOpportunityCount = lost,
                    ExpiredCount = expired,
                    ConversionRate = decided > 0 ? (double)accepted / decided * 100.0 : 0.0,
                    AverageProposalRounds = items.Average(i => (double)i.ProposalRounds),
                    TotalOfferedAmount = items.Sum(i => i.Latest.OfferedAmount),
                    AcceptedOfferedAmount = acceptedOffered,
                    AcceptedMarginPercent = acceptedOffered > 0
                        ? (double)((acceptedOffered - acceptedCosting) / acceptedOffered * 100m)
                        : 0.0
                };
            })
            .OrderByDescending(c => c.AcceptedOfferedAmount)
            .ThenByDescending(c => c.InquiryCount)
            .ToList();
    }

    private static List<RateOfferRejectionLogDto> BuildLostOpportunitiesLog(
        List<PricedQuotation> pricedQuotations,
        Dictionary<Guid, string> customerNames,
        Dictionary<Guid, (string Actor, DateTimeOffset OccurredAt)> expiryEvents)
    {
        return pricedQuotations
            .Where(p => p.Entity.Status is QuotationStatus.Rejected or QuotationStatus.AutoDeclined or QuotationStatus.Expired)
            .OrderByDescending(p => p.Entity.RejectedAt ?? p.Entity.ValidUntil ?? new DateTimeOffset(DateTime.SpecifyKind(p.Entity.CreatedAt, DateTimeKind.Utc)))
            .Select(p =>
            {
                var q = p.Entity;
                var isExpired = q.Status == QuotationStatus.Expired;
                var expiry = isExpired && expiryEvents.TryGetValue(q.Id, out var e) ? e : default((string Actor, DateTimeOffset OccurredAt)?);
                var stage = isExpired
                    ? "Expired Offer"
                    : q.IssuedAt.HasValue
                        ? "Lost Opportunity (Client Declined)"
                        : "Internal Costing Rejected";

                var roundLabel = q.RevisionNumber switch
                {
                    <= 1 => "1st Proposal",
                    2 => "2nd Proposal",
                    3 => "3rd Proposal",
                    _ => $"{q.RevisionNumber}th Proposal"
                };

                return new RateOfferRejectionLogDto
                {
                    QuotationId = q.Id,
                    ReferenceNumber = q.ReferenceNumber,
                    CustomerName = customerNames.GetValueOrDefault(q.CustomerId, "Unknown Client"),
                    FreightMode = q.FreightMode.ToString(),
                    ProposalRound = roundLabel,
                    Stage = stage,
                    Currency = q.Currency,
                    CostingAmount = p.CostingAmount,
                    OfferedAmount = p.OfferedAmount,
                    MarginPercent = p.MarginPercent,
                    RejectedBy = isExpired ? expiry?.Actor : q.RejectedBy,
                    OccurredAt = isExpired ? expiry?.OccurredAt ?? q.ValidUntil : q.RejectedAt ?? q.ValidUntil,
                    Reason = q.Status == QuotationStatus.Expired
                        ? (q.ValidUntil.HasValue ? $"Valid until {q.ValidUntil.Value:MMM dd, yyyy} elapsed without client confirmation" : "Validity window elapsed")
                        : q.RejectionReason
                };
            })
            .ToList();
    }
}
