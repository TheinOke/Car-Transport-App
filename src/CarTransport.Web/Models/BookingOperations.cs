namespace CarTransport.Web.Models;

public sealed class BookingSummaryRow
{
    public int BookingId { get; set; }
    public string BookingStatus { get; set; } = "";
}

public sealed class BookingPayment
{
    public int PaymentId { get; set; }
    public int BookingId { get; set; }
    public int? RentalExtensionId { get; set; }
    public Guid? SubmissionId { get; set; }
    public required string EntryType { get; set; }
    public decimal Amount { get; set; }
    public DateTime RecordedAtUtc { get; set; }
}

public sealed class StaffMember
{
    public int StaffMemberId { get; set; }
    public required string FullName { get; set; }
    public bool IsActive { get; set; } = true;
}
