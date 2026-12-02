using Microsoft.Extensions.Logging.Abstractions;
using MockQueryable;
using NSubstitute;
using Trackwise.Application.Abstractions.Integrations.Monday;
using Trackwise.Application.Abstractions.Modules.Operations.FreightForwarding;
using Trackwise.Application.Modules.Integrations.Monday.Services;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Persistence;
using Trackwise.Domain.Primitives.Enums;
using Xunit;

namespace Trackwise.Application.Tests.Monday;

public class MondaySyncServiceTests
{
    private const long BookingsBoard = 500;
    private const long TariffItem = 9001;

    private readonly ITenantUnitOfWork tenantUow = Substitute.For<ITenantUnitOfWork>();
    private readonly IMondayClient monday = Substitute.For<IMondayClient>();
    private readonly IWorkfileReferenceGenerator references = Substitute.For<IWorkfileReferenceGenerator>();
    private readonly ITenantRepository<MondayItem, Guid> itemRepo = Substitute.For<ITenantRepository<MondayItem, Guid>>();
    private readonly ITenantRepository<MondayStatusChange, Guid> changeRepo =
        Substitute.For<ITenantRepository<MondayStatusChange, Guid>>();

    private readonly List<MondayItem> items = [];
    private readonly List<MondayStatusChange> changes = [];
    private readonly List<MondayItem> addedItems = [];
    private readonly List<MondayStatusChange> addedChanges = [];
    private readonly MondaySyncService sut;

    public MondaySyncServiceTests()
    {
        tenantUow.Repository<MondayItem>().Returns(itemRepo);
        tenantUow.Repository<MondayStatusChange>().Returns(changeRepo);
        itemRepo.Query().Returns(_ => items.BuildMock());
        changeRepo.Query().Returns(_ => changes.BuildMock());
        itemRepo.When(r => r.AddAsync(Arg.Any<MondayItem>(), Arg.Any<CancellationToken>()))
            .Do(c => addedItems.Add(c.Arg<MondayItem>()));
        changeRepo.When(r => r.AddAsync(Arg.Any<MondayStatusChange>(), Arg.Any<CancellationToken>()))
            .Do(c => addedChanges.Add(c.Arg<MondayStatusChange>()));
        references.NextAsync(WorkfileSeries.Reefer, Arg.Any<CancellationToken>()).Returns("BKN-RFV0042-26-M");

        sut = new MondaySyncService(tenantUow, monday, references, NullLogger<MondaySyncService>.Instance);
    }

    [Fact]
    public async Task New_booking_is_numbered_priced_from_its_tariff_and_written_back()
    {
        items.Add(new MondayItem { Kind = MondayBoardKind.Tariff, ItemId = TariffItem, Name = "Binan 4T", Amount = 16300 });
        var snapshot = Booking(1, "Pending");
        monday.GetItemsAsync(Arg.Any<IReadOnlyCollection<long>>(), Arg.Any<CancellationToken>()).Returns([snapshot]);

        await sut.SyncItemsAsync(MondayBoardKind.Booking, [1]);

        var booking = Assert.Single(addedItems);
        Assert.Equal("BKN-RFV0042-26-M", booking.ReferenceNumber);
        Assert.Equal(16300, booking.Amount);
        Assert.Null(booking.SyncProblem);
        var first = Assert.Single(addedChanges);
        Assert.Equal(("Pending", MondayChangeSource.FirstSeen), (first.ToStatus, first.Source));
        await monday.Received(1).ChangeColumnValuesAsync(BookingsBoard, 1,
            Arg.Is<IReadOnlyDictionary<string, object>>(v =>
                (string)v["tw_ref"] == "BKN-RFV0042-26-M" &&
                (string)v["b_price"] == "16300" &&
                ((MondayStatusLabel)v["tw_sync"]).Label == "Synced"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Number_already_on_the_row_is_kept_not_reissued()
    {
        var snapshot = Booking(1, "Pending", reference: "BKN-RFV0007-26-M");
        monday.GetItemsAsync(Arg.Any<IReadOnlyCollection<long>>(), Arg.Any<CancellationToken>()).Returns([snapshot]);

        await sut.SyncItemsAsync(MondayBoardKind.Booking, [1]);

        Assert.Equal("BKN-RFV0007-26-M", Assert.Single(addedItems).ReferenceNumber);
        await references.DidNotReceiveWithAnyArgs().NextAsync(default!, default);
    }

    [Fact]
    public async Task Status_change_seen_by_a_reread_is_logged_then_replaced_by_the_activity_log_time()
    {
        var existing = Existing(1, "Pending");
        monday.GetItemsAsync(Arg.Any<IReadOnlyCollection<long>>(), Arg.Any<CancellationToken>())
            .Returns([Booking(1, "Confirmed")]);

        await sut.SyncItemsAsync(MondayBoardKind.Booking, [1]);

        var logged = Assert.Single(addedChanges);
        Assert.Equal(("Pending", "Confirmed", MondayChangeSource.Webhook),
            (logged.FromStatus, logged.ToStatus, logged.Source));
        Assert.Equal("Confirmed", existing.Status);

        // The catch-up then reads the same change from the activity log, with its exact time.
        changes.Add(logged);
        var exact = logged.ChangedAt.AddMinutes(-2);
        var state = new MondayBoardSync { Kind = MondayBoardKind.Booking, BoardId = BookingsBoard, ActivityCursor = exact.AddHours(-1) };
        SetupBoardSync(state);
        monday.GetActivityAsync(BookingsBoard, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns([new MondayActivity("a1", "update_column_value", 1, exact, 77, "b_status", "Confirmed", "Pending")]);

        await sut.CatchUpAsync(new MondayTenantBoards { Bookings = BookingsBoard });

        Assert.Single(addedChanges);
        Assert.Equal((exact, 77L, MondayChangeSource.ActivityLog), (logged.ChangedAt, logged.ChangedBy!.Value, logged.Source));
        Assert.Equal(exact, existing.StatusSince);
        Assert.Equal(exact, state.ActivityCursor);
    }

    [Fact]
    public async Task Activity_on_TrackWise_columns_alone_does_not_trigger_a_reread()
    {
        Existing(1, "Pending");
        var state = new MondayBoardSync { Kind = MondayBoardKind.Booking, BoardId = BookingsBoard, ActivityCursor = DateTime.UtcNow.AddHours(-1) };
        SetupBoardSync(state);
        monday.GetActivityAsync(BookingsBoard, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns([new MondayActivity("a1", "update_column_value", 1, DateTime.UtcNow, 1, "tw_ref", null, null)]);

        await sut.CatchUpAsync(new MondayTenantBoards { Bookings = BookingsBoard });

        await monday.DidNotReceiveWithAnyArgs().GetItemsAsync(default!, default);
    }

    [Fact]
    public async Task Unknown_status_and_missing_links_are_flagged_as_an_error_on_the_row()
    {
        var snapshot = Booking(1, "Waiting", tariff: null, quotation: null);
        monday.GetItemsAsync(Arg.Any<IReadOnlyCollection<long>>(), Arg.Any<CancellationToken>()).Returns([snapshot]);

        await sut.SyncItemsAsync(MondayBoardKind.Booking, [1]);

        var problem = Assert.Single(addedItems).SyncProblem;
        Assert.Contains("Unknown status 'Waiting'", problem);
        Assert.Contains("No quotation linked", problem);
        Assert.Contains("No tariff line linked", problem);
        await monday.Received(1).ChangeColumnValuesAsync(BookingsBoard, 1,
            Arg.Is<IReadOnlyDictionary<string, object>>(v => ((MondayStatusLabel)v["tw_sync"]).Label == "Error"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Nothing_is_written_back_when_Monday_already_shows_the_same_values()
    {
        Existing(1, "Pending", reference: "BKN-RFV0042-26-M");
        items.Add(new MondayItem { Kind = MondayBoardKind.Tariff, ItemId = TariffItem, Name = "Binan 4T", Amount = 16300 });
        var snapshot = Booking(1, "Pending", reference: "BKN-RFV0042-26-M", price: "16300", sync: "Synced");
        monday.GetItemsAsync(Arg.Any<IReadOnlyCollection<long>>(), Arg.Any<CancellationToken>()).Returns([snapshot]);

        await sut.SyncItemsAsync(MondayBoardKind.Booking, [1]);

        await monday.DidNotReceiveWithAnyArgs().ChangeColumnValuesAsync(default, default, default!, default);
    }

    [Fact]
    public async Task Row_Monday_no_longer_returns_is_kept_but_marked_removed()
    {
        var existing = Existing(1, "Pending");
        monday.GetItemsAsync(Arg.Any<IReadOnlyCollection<long>>(), Arg.Any<CancellationToken>()).Returns([]);

        await sut.SyncItemsAsync(MondayBoardKind.Booking, [1]);

        Assert.True(existing.IsRemoved);
    }

    private MondayItem Existing(long id, string status, string? reference = null)
    {
        var item = new MondayItem
        {
            Kind = MondayBoardKind.Booking, BoardId = BookingsBoard, ItemId = id, Name = "Booking", Status = status,
            ReferenceNumber = reference
        };
        items.Add(item);
        changes.Add(new MondayStatusChange
        {
            MondayItemId = item.Id, ItemId = id, Kind = MondayBoardKind.Booking, ToStatus = status,
            ChangedAt = DateTime.UtcNow.AddDays(-1), Source = MondayChangeSource.FirstSeen
        });
        return item;
    }

    private void SetupBoardSync(MondayBoardSync state)
    {
        var repo = Substitute.For<ITenantRepository<MondayBoardSync, Guid>>();
        repo.GetAsync(Arg.Any<System.Linq.Expressions.Expression<Func<MondayBoardSync, bool>>>(),
            Arg.Any<CancellationToken>()).Returns(state);
        tenantUow.Repository<MondayBoardSync>().Returns(repo);
    }

    private static MondayItemSnapshot Booking(long id, string status, string? reference = null, string? price = null,
        string? sync = null, long? tariff = TariffItem, long? quotation = 7001)
    {
        var columns = new Dictionary<string, MondayColumnValue>
        {
            ["b_status"] = new("status", status, []),
            ["b_date"] = new("date", "2026-12-03", []),
            ["b_size"] = new("dropdown", "4 Tonner", []),
            ["b_account"] = new("board_relation", null, [6001]),
            ["b_quote"] = new("board_relation", null, quotation is { } q ? [q] : []),
            ["b_tariff"] = new("board_relation", null, tariff is { } t ? [t] : []),
            ["tw_ref"] = new("text", reference, []),
            ["tw_sync"] = new("status", sync, []),
            ["tw_note"] = new("text", null, []),
            ["b_price"] = new("numbers", price, [])
        };
        return new MondayItemSnapshot(id, BookingsBoard, "HMI Dec 3", "Bookings", "active",
            DateTime.UtcNow.AddDays(-2), DateTime.UtcNow, 0, columns);
    }
}
