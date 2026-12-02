using MockQueryable;
using NSubstitute;
using Trackwise.Application.Modules.Platform.Reports.Queries;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Persistence;
using Trackwise.Domain.Primitives.Enums;
using Xunit;

namespace Trackwise.Application.Tests.Monday;

public class CclPipelineReportHandlerTests
{
    private static readonly DateTime T0 = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly List<MondayItem> items = [];
    private readonly List<MondayStatusChange> changes = [];
    private readonly CclPipelineReportHandler sut;

    public CclPipelineReportHandlerTests()
    {
        var uow = Substitute.For<ITenantUnitOfWork>();
        var itemRepo = Substitute.For<ITenantRepository<MondayItem, Guid>>();
        var changeRepo = Substitute.For<ITenantRepository<MondayStatusChange, Guid>>();
        var syncRepo = Substitute.For<ITenantRepository<MondayBoardSync, Guid>>();
        uow.Repository<MondayItem>().Returns(itemRepo);
        uow.Repository<MondayStatusChange>().Returns(changeRepo);
        uow.Repository<MondayBoardSync>().Returns(syncRepo);
        itemRepo.Query().Returns(_ => items.BuildMock());
        changeRepo.Query().Returns(_ => changes.BuildMock());
        syncRepo.Query().Returns(_ => new List<MondayBoardSync>().BuildMock());
        sut = new CclPipelineReportHandler(uow);
    }

    [Fact]
    public async Task Counts_the_funnel_and_times_each_closed_status()
    {
        var account = Add(MondayBoardKind.Account, 1, "Active");
        account.Name = "HMI";
        var inquiry = Add(MondayBoardKind.Inquiry, 2, "Won", account: 1);
        Add(MondayBoardKind.Inquiry, 3, "Lost", account: 1, reason: "Price");
        var quote = Add(MondayBoardKind.Quotation, 4, "Accepted", account: 1);
        quote.InquiryItemId = inquiry.ItemId;
        quote.SubitemCount = 2;
        var booking = Add(MondayBoardKind.Booking, 5, "Delivered", account: 1);
        booking.Amount = 16300;
        booking.QuotationItemId = 4;
        Add(MondayBoardKind.Booking, 6, "Pending", account: 1);

        Log(booking, "Pending", T0);
        Log(booking, "Confirmed", T0.AddHours(2));
        Log(booking, "Delivered", T0.AddHours(10));

        var dto = (await sut.Handle(new CclPipelineReportQuery(), CancellationToken.None)).Value!;

        Assert.Equal((2, 1, 1, 1), (dto.Inquiries, dto.InquiriesQuoted, dto.InquiriesWon, dto.InquiriesLost));
        Assert.Equal(50, dto.InquiryWinPercent);
        Assert.Equal(100, dto.QuoteAcceptPercent);
        Assert.Equal((2, 1, 1), (dto.Bookings, dto.BookingsDelivered, dto.BookingsWithoutQuotation));
        Assert.Equal(16300, dto.DeliveredRevenue);
        Assert.Equal(2, dto.AverageProposalRounds);
        Assert.Contains(dto.StageTimes, s => s.Status == "Pending" && s.AverageHours == 2);
        Assert.Contains(dto.StageTimes, s => s.Status == "Confirmed" && s.AverageHours == 8);
        Assert.DoesNotContain(dto.StageTimes, s => s.Status == "Delivered");
        Assert.Contains(dto.Reasons, r => r.Reason == "Price" && r.Count == 1);
        Assert.Equal("HMI", Assert.Single(dto.Clients).Client);
    }

    [Fact]
    public async Task Open_rows_waiting_too_long_are_listed_as_stuck()
    {
        var old = Add(MondayBoardKind.Quotation, 1, "Sent");
        old.StatusSince = DateTime.UtcNow.AddDays(-5);
        var fresh = Add(MondayBoardKind.Quotation, 2, "Sent");
        fresh.StatusSince = DateTime.UtcNow.AddHours(-3);
        var closed = Add(MondayBoardKind.Quotation, 3, "Accepted");
        closed.StatusSince = DateTime.UtcNow.AddDays(-9);

        var dto = (await sut.Handle(new CclPipelineReportQuery { StuckDays = 3 }, CancellationToken.None)).Value!;

        Assert.Equal("Q1", Assert.Single(dto.Stuck).Name);
    }

    private MondayItem Add(MondayBoardKind kind, long id, string status, long? account = null, string? reason = null)
    {
        var item = new MondayItem
        {
            Kind = kind, ItemId = id, Name = $"Q{id}", Status = status, AccountItemId = account, Reason = reason,
            Date = new DateOnly(2026, 12, 1), MondayCreatedAt = T0
        };
        items.Add(item);
        return item;
    }

    private void Log(MondayItem item, string to, DateTime at) =>
        changes.Add(new MondayStatusChange
        {
            MondayItemId = item.Id, ItemId = item.ItemId, Kind = item.Kind, ToStatus = to, ChangedAt = at
        });
}
