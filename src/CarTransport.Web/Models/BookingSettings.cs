namespace CarTransport.Web.Models;

public sealed class BookingSettings
{
    public byte BookingSettingsId { get; set; }
    public decimal DepositPercentage { get; set; }
    public short SelfDriveTurnaroundMinutes { get; set; }
}
