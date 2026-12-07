namespace CarTransport.Web.Models;

public sealed record BookingDetailsViewModel(
    string BookingReference,
    string CustomerName,
    IReadOnlyList<ReservationRowViewModel> Reservations);

public sealed record ReservationRowViewModel(
    string VehicleType,
    string ServiceType,
    TimeOnly PickupTime);
