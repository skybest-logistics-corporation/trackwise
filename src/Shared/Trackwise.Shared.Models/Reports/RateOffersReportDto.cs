namespace Trackwise.Shared.Models;

public record RateOffersReportDto
{
    public int TotalInquiries { get; set; }
    public int TotalProposalVersions { get; set; }
    public int SentToClientCount { get; set; }
    public int AcceptedCount { get; set; }
    public int ConvertedToBookingCount { get; set; }
    public int ClientDeclinedCount { get; set; }
    public int InternalRejectedCount { get; set; }
    public int ExpiredCount { get; set; }
    public double SalesConversionRate { get; set; }
    public double LostOpportunityRate { get; set; }
    public double BookingConversionRate { get; set; }
    public double AverageProposalRounds { get; set; }
    public double AverageDaysToDecision { get; set; }
    public decimal TotalAcceptedOfferedAmount { get; set; }
    public decimal TotalAcceptedCostingAmount { get; set; }
    public decimal TotalAcceptedMarginAmount { get; set; }
    public double AverageAcceptedMarginPercent { get; set; }
    public decimal TotalLostOfferedAmount { get; set; }
    public double AverageLostMarginPercent { get; set; }
    public IReadOnlyList<RateOfferPipelineStageDto> PipelineBreakdown { get; set; } = [];
    public IReadOnlyList<ProposalRoundBreakdownDto> ProposalRoundsBreakdown { get; set; } = [];
    public IReadOnlyList<FreightModeConversionDto> FreightModeBreakdown { get; set; } = [];
    public IReadOnlyList<CostingMarginSummaryDto> CostingMarginComparison { get; set; } = [];
    public IReadOnlyList<ClientRateOfferConversionDto> ClientConversions { get; set; } = [];
    public IReadOnlyList<RateOfferRejectionLogDto> LostOpportunities { get; set; } = [];
}

public record RateOfferPipelineStageDto
{
    public string Stage { get; set; } = string.Empty;
    public int Count { get; set; }
    public decimal TotalCostingAmount { get; set; }
    public decimal TotalOfferedAmount { get; set; }
    public decimal TotalMarginAmount { get; set; }
    public double Percentage { get; set; }
}

public record ProposalRoundBreakdownDto
{
    public string ProposalRound { get; set; } = string.Empty;
    public int InquiryCount { get; set; }
    public int AcceptedCount { get; set; }
    public int LostOpportunityCount { get; set; }
    public int ExpiredCount { get; set; }
    public double ConversionRate { get; set; }
    public double AverageDaysToDecision { get; set; }
    public decimal TotalOfferedAmount { get; set; }
}

public record FreightModeConversionDto
{
    public string FreightMode { get; set; } = string.Empty;
    public int InquiryCount { get; set; }
    public int SentToClientCount { get; set; }
    public int AcceptedCount { get; set; }
    public int LostOpportunityCount { get; set; }
    public double ConversionRate { get; set; }
    public decimal TotalCostingAmount { get; set; }
    public decimal TotalOfferedAmount { get; set; }
    public double AverageMarginPercent { get; set; }
}

public record CostingMarginSummaryDto
{
    public string OutcomeGroup { get; set; } = string.Empty;
    public int OfferCount { get; set; }
    public decimal TotalCostingAmount { get; set; }
    public decimal TotalOfferedAmount { get; set; }
    public decimal TotalDifferenceAmount { get; set; }
    public double MarginPercentage { get; set; }
}

public record ClientRateOfferConversionDto
{
    public Guid CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public int InquiryCount { get; set; }
    public int SentToClientCount { get; set; }
    public int AcceptedCount { get; set; }
    public int ConvertedToBookingCount { get; set; }
    public int LostOpportunityCount { get; set; }
    public int ExpiredCount { get; set; }
    public double ConversionRate { get; set; }
    public double AverageProposalRounds { get; set; }
    public decimal TotalOfferedAmount { get; set; }
    public decimal AcceptedOfferedAmount { get; set; }
    public double AcceptedMarginPercent { get; set; }
}

public record RateOfferRejectionLogDto
{
    public Guid QuotationId { get; set; }
    public string ReferenceNumber { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string FreightMode { get; set; } = string.Empty;
    public string ProposalRound { get; set; } = string.Empty;
    public string Stage { get; set; } = string.Empty;
    public string Currency { get; set; } = string.Empty;
    public decimal CostingAmount { get; set; }
    public decimal OfferedAmount { get; set; }
    public double MarginPercent { get; set; }
    public string? RejectedBy { get; set; }
    public DateTimeOffset? OccurredAt { get; set; }
    public string? Reason { get; set; }
}
