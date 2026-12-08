using System.ComponentModel.DataAnnotations;
using CarTransport.Web.Models;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CarTransport.Web.Areas.Admin.Models;

public sealed class AdminLogin
{
    [Required, StringLength(100)]
    public string Username { get; set; } = "";

    [Required, StringLength(256), DataType(DataType.Password)]
    public string Password { get; set; } = "";

    public string? ReturnUrl { get; set; }
}

public sealed record FleetViewModel(IReadOnlyList<Vehicle> Vehicles, IReadOnlyList<Driver> Drivers);

public sealed class AddVehicleInput
{
    [Required, StringLength(40), Display(Name = "Registration number")]
    public string RegistrationNumber { get; set; } = "";
    [Display(Name = "Car model")]
    public int? VehicleModelId { get; set; }
    [Required, Display(Name = "Branch")]
    public int? BranchId { get; set; }
    [Range(1, 255), Display(Name = "Passenger capacity")]
    public byte PassengerCapacity { get; set; }
    [ValidateNever]
    public IReadOnlyList<SelectListItem> VehicleModels { get; set; } = [];
    [ValidateNever]
    public IReadOnlyList<SelectListItem> Branches { get; set; } = [];
}

public sealed class AddDriverInput
{
    [Required, StringLength(160), Display(Name = "Full name")]
    public string FullName { get; set; } = "";
    [Required, StringLength(40)]
    public string Phone { get; set; } = "";
}

public sealed class AddCarTypeInput
{
    [Required, StringLength(80), Display(Name = "Car type")]
    public string Name { get; set; } = "";
}

public sealed class AssignmentInput
{
    [Required, Display(Name = "Vehicle")]
    public int? VehicleId { get; set; }

    [Display(Name = "Driver")]
    public int? DriverId { get; set; }

    [Range(typeof(decimal), "0.01", "99999999999999999.99", ParseLimitsInInvariantCulture = true)]
    [Display(Name = "Quoted price")]
    public decimal? BasePrice { get; set; }
}

public sealed record AssignmentPage(
    VehicleReservation Reservation, string BookingReference, string CurrencyCode, string? BranchName,
    IReadOnlyList<SelectListItem> Vehicles, IReadOnlyList<SelectListItem> Drivers, AssignmentInput Input);

public sealed record DispatchBooking(
    int Id, string Reference, string CustomerName, string Currency, string Status, decimal Paid,
    IReadOnlyList<DispatchReservation> Reservations)
{
    public decimal Total => Reservations.Where(row => row.Status != VehicleReservation.Cancelled).Sum(row => row.Price);
}

public sealed record DispatchReservation(
    int Id, string Type, string Service, string Status, DateTime Start, DateTime End,
    string? Vehicle, string? Driver, decimal Price, DateTime? StartedAt, DateTime? EndedAt, DateTime? ReadyAt);
