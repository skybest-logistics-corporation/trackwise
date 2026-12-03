namespace Trackwise.Application.Abstractions.Integrations.Monday;

/// <summary>
/// Column ids on the CCL MARKETING boards (read 2026-12-03). Subitem columns are found by type
/// (the status column, the date columns), so they need no ids here.
/// </summary>
public sealed class CclSalesColumns
{
    // TELEMARKETING (CCL & FORWARDING)
    public string DealStatus { get; set; } = "color_mkx6edkj";
    public string DealOwner { get; set; } = "person";
    public string DealDate { get; set; } = "date4";
    public string DealService { get; set; } = "dropdown_mkx4yng";
    public string DealCommodity { get; set; } = "text_mkx4sa8z";

    // Rate Offer Reference list
    public string QuoteClient { get; set; } = "dropdown_mkzdg9da";
    public string QuoteService { get; set; } = "dropdown_mm1rqz5";
    public string QuoteInquiryDate { get; set; } = "date4";
    public string QuoteSentDate { get; set; } = "date_mkzdch1j";
    public string QuoteStatus { get; set; } = "color_mkzd6sx";
    public string QuoteRemarks { get; set; } = "text_mkzda2jz";
    public string QuoteSecondProposal { get; set; } = "text_mkzdpkpb";
    public string QuoteThirdProposal { get; set; } = "text_mkzdktcy";

    // CCL CLIENT UPDATE
    public string ClientStatus { get; set; } = "color_mm5re82e";
    public string ClientOwner { get; set; } = "dropdown_mm5r7ww4";
    public string ClientService { get; set; } = "dropdown_mm5ra19n";
    public string ClientFrequency { get; set; } = "color_mm5rzj";
    public string ClientContract { get; set; } = "text_mm5rha8f";
    public string ClientRatesUpdated { get; set; } = "text_mm5rvxc0";

    // COLD STORAGE INQUIRY
    public string LeadStatus { get; set; } = "status";
    public string LeadDate { get; set; } = "date4";
    public string LeadCompany { get; set; } = "text_mm44e918";
    public string LeadServices { get; set; } = "dropdown_mm441ra1";
}
