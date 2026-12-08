namespace CarTransport.Web.Models;

public sealed class VehicleModel
{
    public int VehicleModelId { get; set; }
    public int VehicleTypeId { get; set; }
    public VehicleType VehicleType { get; set; } = null!;
    public required string Brand { get; set; }
    public required string Model { get; set; }
    public decimal HourlyRate { get; set; }
    public decimal DailyRate { get; set; }
    public bool IsActive { get; set; } = true;

    public string DisplayName => $"{Brand} {Model}";
}
