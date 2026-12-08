namespace CarTransport.Web.Models;

public sealed class Vehicle
{
    public int VehicleId { get; set; }
    public int VehicleTypeId { get; set; }
    public VehicleType VehicleType { get; set; } = null!;
    public int? VehicleModelId { get; set; }
    public VehicleModel? VehicleModel { get; set; }
    public int BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    public required string RegistrationNumber { get; set; }
    public byte PassengerCapacity { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class Driver
{
    public int DriverId { get; set; }
    public required string FullName { get; set; }
    public required string Phone { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class VehicleUnavailability
{
    public int VehicleUnavailabilityId { get; set; }
    public int VehicleId { get; set; }
    public DateTime StartsAtUtc { get; set; }
    public DateTime? EndsAtUtc { get; set; }
}

public sealed class DriverUnavailability
{
    public int DriverUnavailabilityId { get; set; }
    public int DriverId { get; set; }
    public DateTime StartsAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
}
