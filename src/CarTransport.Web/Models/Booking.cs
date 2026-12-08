namespace CarTransport.Web.Models;

public sealed class Booking
{
    public int BookingId { get; set; }
    public required string BookingReference { get; set; }
    public int CustomerId { get; set; }
    public Guid? CustomerAccessId { get; set; }
    public Customer Customer { get; set; } = null!;
    public required string CurrencyCode { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ConfirmedAtUtc { get; set; }
    public decimal? DepositPercentageAtConfirmation { get; set; }
    public decimal? RequiredDepositAmount { get; set; }
    public List<VehicleReservation> Reservations { get; } = [];
}
