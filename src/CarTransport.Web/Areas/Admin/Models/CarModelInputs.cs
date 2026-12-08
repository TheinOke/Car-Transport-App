using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CarTransport.Web.Areas.Admin.Models;

public class CarRatesInput : IValidatableObject
{
    [Required, Range(typeof(decimal), "0.01", "99999999999999999.99", ParseLimitsInInvariantCulture = true)]
    [Display(Name = "Hourly rate (MMK)")]
    public decimal? HourlyRate { get; set; }

    [Required, Range(typeof(decimal), "0.01", "99999999999999999.99", ParseLimitsInInvariantCulture = true)]
    [Display(Name = "Daily rate (MMK)")]
    public decimal? DailyRate { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (HourlyRate is decimal hourly && decimal.Round(hourly, 2) != hourly)
        {
            yield return new ValidationResult("Enter an hourly rate with at most two decimal places.", [nameof(HourlyRate)]);
        }
        if (DailyRate is decimal daily && decimal.Round(daily, 2) != daily)
        {
            yield return new ValidationResult("Enter a daily rate with at most two decimal places.", [nameof(DailyRate)]);
        }
    }
}

public sealed class AddCarModelInput : CarRatesInput
{
    [Required, StringLength(80), Display(Name = "Brand name")]
    public string Brand { get; set; } = "";

    [Required, StringLength(80)]
    public string Model { get; set; } = "";

    [Required, Display(Name = "Car type")]
    public int? VehicleTypeId { get; set; }

    [ValidateNever]
    public IReadOnlyList<SelectListItem> VehicleTypes { get; set; } = [];
}

public sealed class LinkCarModelInput
{
    [Required, Display(Name = "Car model")]
    public int? VehicleModelId { get; set; }

    [ValidateNever]
    public IReadOnlyList<SelectListItem> VehicleModels { get; set; } = [];
}
