namespace CarTransport.Web.Models;

public sealed record BookingListRowViewModel(
    int BookingId,
    string BookingReference,
    string CustomerName,
    DateTime CreatedAtUtc,
    int ReservationCount,
    string Status = VehicleReservation.Draft);

public sealed record BookingDetailsViewModel(
    string BookingReference,
    string CustomerName,
    string CurrencyCode,
    IReadOnlyList<ReservationRowViewModel> Reservations);

public sealed record ReservationRowViewModel(
    string VehicleType,
    string ServiceType,
    string ReservationStatus,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    decimal BasePrice,
    string? BillingUnit,
    int? BillableUnits,
    decimal? UnitRate);
