namespace CarTransport.Web.Models;

public sealed class VehicleReservation
{
    public const string SelfDrive = "SelfDrive";
    public const string Chauffeured = "Chauffeured";
    public const string Draft = "Draft";
    public const string Confirmed = "Confirmed";
    public const string Active = "Active";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";

    public int VehicleReservationId { get; set; }
    public int BookingId { get; set; }
    public int? VehicleId { get; set; }
    public Vehicle? Vehicle { get; set; }
    public int? DriverId { get; set; }
    public Driver? Driver { get; set; }
    public int RequestedVehicleTypeId { get; set; }
    public VehicleType RequestedVehicleType { get; set; } = null!;
    public int? RequestedVehicleModelId { get; set; }
    public VehicleModel? RequestedVehicleModel { get; set; }
    public string? ModelDisplayName { get; set; }
    public string? BillingUnit { get; set; }
    public int? BillableUnits { get; set; }
    public decimal? UnitRate { get; set; }
    public int? BranchId { get; set; }
    public required string ServiceType { get; set; }
    public string ReservationStatus { get; set; } = Draft;
    public DateTime StartsAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public string? PickupAddress { get; set; }
    public string? DestinationAddress { get; set; }
    public decimal BasePrice { get; set; }
    public short? TurnaroundMinutes { get; set; }
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? EndedAtUtc { get; set; }
    public DateTime? ReadyAtUtc { get; set; }
    public int? ReadyByStaffId { get; set; }
    public StaffMember? ReadyByStaff { get; set; }

    public static string ServiceLabel(string serviceType) =>
        serviceType == SelfDrive ? "Self-drive" : "With driver";
}
