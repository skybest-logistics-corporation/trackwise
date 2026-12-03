namespace Trackwise.Application.Abstractions.Integrations.Monday;

/// <summary>
/// Column ids on the CCL operations boards. Defaults: the real boards. Columns starting with
/// <c>x_</c> are the ones added for the report (master links, loading checks, kilos); until they
/// exist on a board the report simply leaves those figures out.
/// </summary>
public sealed class CclOperationsColumns
{
    // Booking board
    public string BookingStatus { get; set; } = "color_mkq1eajf";
    public string BookingClientLink { get; set; } = "x_client";

    // Dispatch board
    public string UnitStatus { get; set; } = "color_mkqbd01t";
    public string DispatchDriver { get; set; } = "dropdown_mkqc7y3p";
    public string DispatchHelper { get; set; } = "dropdown_mkqcxqxw";
    public string DispatchBookingLink { get; set; } = "board_relation_mm1qfya5";
    public string DispatchDriverLink { get; set; } = "x_driver";
    public string DispatchHelperLink { get; set; } = "x_helper";
    public string DispatchTrips { get; set; } = "x_trips";

    // Delivery monitoring board (trips)
    public string TripDispatchLink { get; set; } = "board_relation_mm1qym44";
    public string TripActualKg { get; set; } = "numeric_mm6d1ckh";
    public string TripGarageDeparture { get; set; } = "hour_mkqbarax";
    public string TripGarageArrival { get; set; } = "hour_mkwx436z";
    public string TripQtyOnDr { get; set; } = "x_dr_qty";
    public string TripQtyLoaded { get; set; } = "x_loaded";
    public string TripKgLoaded { get; set; } = "x_kg_loaded";
    public string TripMissingNote { get; set; } = "x_missing_note";

    // Drop subitems
    public string DropOutlet { get; set; } = "text_mkqbng8v";
    public string DropOutletLink { get; set; } = "x_outlet";
    public string DropTempArrival { get; set; } = "text_mkqabpgr";
    public string DropCutoff { get; set; } = "hour_mkqbr172";
    public string DropArrival { get; set; } = "hour_mkqazx5y";
    public string DropDeparture { get; set; } = "hour_mkqak2sg";
    public string DropBoxes { get; set; } = "numeric_mkqab1mm";
    public string DropStatus { get; set; } = "status";
    public string DropKgBoxes { get; set; } = "x_kg_box";
    public string DropKgSpecial { get; set; } = "x_kg_spec";

    // Master lists
    public string ClientTempMin { get; set; } = "c_tmin";
    public string ClientTempMax { get; set; } = "c_tmax";
    public string PersonRate2T { get; set; } = "h_rate2";
    public string PersonRate4T { get; set; } = "h_rate4";
    public string PersonBasePay { get; set; } = "h_base";
}
