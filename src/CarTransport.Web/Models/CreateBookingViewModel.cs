using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CarTransport.Web.Models;

public sealed class CreateBookingViewModel
{
    public Guid DraftId { get; set; }

    public List<ReservationInput> Reservations { get; set; } = [];

    [BindNever]
    public IReadOnlyList<SelectListItem> VehicleModels { get; set; } = [];

    [BindNever]
    public IReadOnlyList<SelectListItem> Branches { get; set; } = [];

    [BindNever, ValidateNever]
    public ReservationInput ReservationTemplate { get; } = new();
}

public sealed class ReservationInput : IValidatableObject
{
    public const string Hour = "Hour";
    public const string Day = "Day";
    public const decimal MaxPrice = 99999999999999999.99m;

    [Required]
    [Display(Name = "Car model")]
    public int? VehicleModelId { get; set; }

    [Required, RegularExpression("Hour|Day", ErrorMessage = "Choose hourly or daily pricing.")]
    [Display(Name = "Rate")]
    public string BillingUnit { get; set; } = Hour;

    [Required]
    [RegularExpression("SelfDrive|Chauffeured", ErrorMessage = "Choose a valid service.")]
    [Display(Name = "Service")]
    public string ServiceType { get; set; } = VehicleReservation.Chauffeured;

    [Display(Name = "Pickup branch")]
    public int? BranchId { get; set; }

    [Required]
    [Display(Name = "Start (Myanmar time)")]
    public DateTime? StartsAtLocal { get; set; }

    [Required]
    [Display(Name = "End (Myanmar time)")]
    public DateTime? EndsAtLocal { get; set; }

    [StringLength(300)]
    [Display(Name = "Pickup address")]
    public string? PickupAddress { get; set; }

    [StringLength(300)]
    [Display(Name = "Destination address")]
    public string? DestinationAddress { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StartsAtLocal is DateTime start && EndsAtLocal is DateTime end
            && end.Ticks / TimeSpan.TicksPerSecond <= start.Ticks / TimeSpan.TicksPerSecond)
        {
            yield return new ValidationResult("The end must be after the start.", [nameof(EndsAtLocal)]);
        }

        if (ServiceType == VehicleReservation.SelfDrive && BranchId is null)
        {
            yield return new ValidationResult("Choose a branch for self-drive.", [nameof(BranchId)]);
        }

        if (ServiceType == VehicleReservation.Chauffeured)
        {
            if (string.IsNullOrWhiteSpace(PickupAddress))
            {
                yield return new ValidationResult("Enter a pickup address for service with a driver.", [nameof(PickupAddress)]);
            }

            if (string.IsNullOrWhiteSpace(DestinationAddress))
            {
                yield return new ValidationResult("Enter a destination address for service with a driver.", [nameof(DestinationAddress)]);
            }
        }
    }

    public VehicleReservation? ToReservation(VehicleModel model)
    {
        var start = MyanmarTime.ToUtc(ToWholeSecond(StartsAtLocal!.Value));
        var end = MyanmarTime.ToUtc(ToWholeSecond(EndsAtLocal!.Value));
        var isDaily = BillingUnit == Day;
        var ticksPerUnit = isDaily ? TimeSpan.TicksPerDay : TimeSpan.TicksPerHour;
        var billableUnits = (int)decimal.Ceiling((decimal)(end - start).Ticks / ticksPerUnit);
        var rate = isDaily ? model.DailyRate : model.HourlyRate;
        var basePrice = billableUnits * rate;
        if (billableUnits <= 0 || basePrice > MaxPrice)
        {
            return null;
        }

        var isSelfDrive = ServiceType == VehicleReservation.SelfDrive;

        return new VehicleReservation
        {
            RequestedVehicleTypeId = model.VehicleTypeId,
            RequestedVehicleModelId = model.VehicleModelId,
            ModelDisplayName = model.DisplayName,
            BillingUnit = BillingUnit,
            BillableUnits = billableUnits,
            UnitRate = rate,
            BasePrice = basePrice,
            ServiceType = ServiceType,
            BranchId = isSelfDrive ? BranchId : null,
            PickupAddress = isSelfDrive ? null : PickupAddress?.Trim(),
            DestinationAddress = isSelfDrive ? null : DestinationAddress?.Trim(),
            StartsAtUtc = start,
            EndsAtUtc = end
        };
    }

    private static DateTime ToWholeSecond(DateTime value) =>
        new(value.Ticks - value.Ticks % TimeSpan.TicksPerSecond);
}
